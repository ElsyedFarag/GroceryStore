using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class PurchaseReturnService : IPurchaseReturnService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public PurchaseReturnService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<PurchaseReturnDto>> CreateAsync(CreatePurchaseReturnDto dto, string? createdByUserId, CancellationToken ct = default)
    {
        var numberTaken = await _uow.PurchaseReturns.ExistsAsync(r => r.ReturnNumber == dto.ReturnNumber, ct);
        if (numberTaken)
            return Result<PurchaseReturnDto>.Failure("يوجد مرتجع بنفس هذا الرقم بالفعل.");

        var invoice = await _uow.PurchaseInvoices.Query()
            .Include(p => p.Items)
            .Include(p => p.Returns).ThenInclude(r => r.Items)
            .FirstOrDefaultAsync(p => p.Id == dto.PurchaseInvoiceId, ct);

        if (invoice is null)
            return Result<PurchaseReturnDto>.Failure("فاتورة الشراء غير موجودة.");

        if (invoice.Status != InvoiceStatus.Approved)
            return Result<PurchaseReturnDto>.Failure("يمكن إرجاع أصناف من فاتورة معتمدة فقط.");

        // Base-unit quantity already returned in *previous* returns of this invoice, per product.
        // PurchaseReturnItem.Quantity is always stored in the product's base unit (it's what
        // actually moves Product.CurrentStock), so this is directly comparable to BaseQuantity.
        var alreadyReturnedBaseQtyByProduct = invoice.Returns
            .SelectMany(r => r.Items)
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        // Resolve each requested return line against the specific invoice line it corresponds to
        // (same product AND same unit it was actually purchased in), instead of blindly matching
        // by ProductId — a product can legitimately appear on more than one line of the same
        // invoice (e.g. bought once by the piece and once by the carton).
        var resolved = new List<(int ProductId, decimal BaseQuantity, decimal LockedUnitPrice)>();
        foreach (var line in dto.Items)
        {
            if (line.Quantity <= 0)
                return Result<PurchaseReturnDto>.Failure($"كمية إرجاع المنتج {line.ProductId} يجب أن تكون أكبر من صفر.");

            var candidateLines = invoice.Items.Where(i => i.ProductId == line.ProductId).ToList();
            if (candidateLines.Count == 0)
                return Result<PurchaseReturnDto>.Failure($"المنتج {line.ProductId} غير موجود في هذه الفاتورة.");

            var invoiceLine = candidateLines.Count == 1
                ? candidateLines[0]
                : candidateLines.FirstOrDefault(i => i.UnitId == line.UnitId);

            if (invoiceLine is null)
                return Result<PurchaseReturnDto>.Failure($"لم يُشترَ المنتج {line.ProductId} بهذه الوحدة في هذه الفاتورة؛ الرجاء اختيار نفس الوحدة التي اشتُري بها.");

            // Refund/credit at the price actually paid on the original invoice line — never
            // trust a client-supplied price, same principle already applied to sales returns.
            // UnitPrice on the invoice line is per purchased unit (e.g. per carton); convert it
            // to a per-base-unit price since Quantity is being converted to base units below.
            var pricePerBaseUnit = invoiceLine.ConversionFactor == 0 ? invoiceLine.UnitPrice : invoiceLine.UnitPrice / invoiceLine.ConversionFactor;
            resolved.Add((invoiceLine.ProductId, line.Quantity * invoiceLine.ConversionFactor, pricePerBaseUnit));
        }

        // Validate against remaining (base-unit) quantity: purchased minus already returned minus
        // what's being returned across this same request (in case the same line is split twice).
        var requestedBaseQtyByProduct = new Dictionary<int, decimal>();
        foreach (var r in resolved)
        {
            var purchasedBaseQty = invoice.Items.Where(i => i.ProductId == r.ProductId).Sum(i => i.BaseQuantity);
            var alreadyReturned = alreadyReturnedBaseQtyByProduct.GetValueOrDefault(r.ProductId);
            requestedBaseQtyByProduct.TryGetValue(r.ProductId, out var requestedSoFar);
            var remaining = purchasedBaseQty - alreadyReturned - requestedSoFar;

            if (r.BaseQuantity > remaining)
                return Result<PurchaseReturnDto>.Failure($"لا يمكن إرجاع هذه الكمية من المنتج {r.ProductId}؛ المتبقي القابل للإرجاع هو {remaining} (بالوحدة الأساسية) فقط بعد خصم أي مرتجعات سابقة.");

            requestedBaseQtyByProduct[r.ProductId] = requestedSoFar + r.BaseQuantity;

            var product = await _uow.Products.GetByIdAsync(r.ProductId, ct);
            if (product is not null && product.CurrentStock < r.BaseQuantity)
                return Result<PurchaseReturnDto>.Failure($"لا يمكن إرجاع هذه الكمية من المنتج '{product.Name}'؛ المتوفر بالمخزون حاليًا ({product.CurrentStock}) أقل من الكمية المطلوب إرجاعها ({r.BaseQuantity}) — على الأرجح جزء منها تم بيعه بالفعل.");
        }

        var total = resolved.Sum(r => r.BaseQuantity * r.LockedUnitPrice);

        var supplier = await _uow.Suppliers.GetByIdAsync(invoice.SupplierId, ct)
            ?? throw new InvalidOperationException("المورد غير موجود أثناء تنفيذ المرتجع.");

        // If we still owe the supplier money on this invoice (unpaid/partially paid), the return
        // just reduces that debt. Only the excess - money we'd already paid beyond what we now
        // owe - comes back to us as actual cash, mirroring how SalesReturnService refunds a
        // customer only after first reducing any account balance they owed us.
        var reduceDebt = Math.Min(total, supplier.CurrentBalance);
        var cashRefund = total - reduceDebt;

        CashBox? cashBox = null;
        if (cashRefund > 0)
        {
            cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
            if (cashBox is null)
                return Result<PurchaseReturnDto>.Failure("لا يوجد درج مفتوح لتسجيل المبلغ النقدي المسترد من المورد. افتح الدرج قبل تنفيذ هذا المرتجع.");
        }

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var purchaseReturn = new PurchaseReturn
            {
                ReturnNumber = dto.ReturnNumber,
                PurchaseInvoiceId = dto.PurchaseInvoiceId,
                Date = dto.Date,
                Notes = dto.Notes,
                TotalAmount = total,
                // Quantity/UnitPrice are stored in the product's base unit (matches
                // Product.CurrentStock), converted from whatever unit was actually purchased in.
                Items = resolved.Select(r => new PurchaseReturnItem
                {
                    ProductId = r.ProductId,
                    Quantity = r.BaseQuantity,
                    UnitPrice = r.LockedUnitPrice
                }).ToList()
            };

            await _uow.PurchaseReturns.AddAsync(purchaseReturn, ct);
            await _uow.SaveChangesAsync(ct); // flush so purchaseReturn.Id is available for ledger references

            foreach (var r in resolved)
            {
                var product = await _uow.Products.GetByIdAsync(r.ProductId, ct)
                    ?? throw new InvalidOperationException($"المنتج {r.ProductId} غير موجود أثناء تنفيذ المرتجع.");

                product.CurrentStock -= r.BaseQuantity;
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.PurchaseReturn,
                    QuantityChange = -r.BaseQuantity,
                    StockBalanceAfter = product.CurrentStock,
                    ReferenceType = nameof(PurchaseReturn),
                    ReferenceId = purchaseReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            supplier.CurrentBalance -= reduceDebt;
            _uow.Suppliers.Update(supplier);

            if (cashRefund > 0 && cashBox is not null)
            {
                cashBox.CurrentBalance += cashRefund;
                _uow.CashBoxes.Update(cashBox);

                await _uow.CashTransactions.AddAsync(new CashTransaction
                {
                    CashBoxId = cashBox.Id,
                    Type = CashTransactionType.Income,
                    Source = CashTransactionSource.PurchaseReturn,
                    Amount = cashRefund,
                    ReferenceType = nameof(PurchaseReturn),
                    ReferenceId = purchaseReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            await _uow.CommitTransactionAsync(ct);

            return Result<PurchaseReturnDto>.Success(await LoadDtoAsync(purchaseReturn.Id, ct));
        }
        catch (DbUpdateConcurrencyException)
        {
            await _uow.RollbackTransactionAsync(ct);
            return Result<PurchaseReturnDto>.Failure("تم تعديل كمية أحد المنتجات في نفس اللحظة من عملية أخرى. الرجاء إعادة المحاولة.");
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    public async Task<PurchaseReturnDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var purchaseReturn = await _uow.PurchaseReturns.Query()
            .Include(r => r.PurchaseInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        return purchaseReturn is null ? null : _mapper.Map<PurchaseReturnDto>(purchaseReturn);
    }

    public async Task<PagedResult<PurchaseReturnDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.PurchaseReturns.Query()
            .Include(r => r.PurchaseInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(r => r.ReturnNumber.Contains(request.SearchTerm));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<PurchaseReturnDto>
        {
            Items = _mapper.Map<List<PurchaseReturnDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private async Task<PurchaseReturnDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var purchaseReturn = await _uow.PurchaseReturns.Query()
            .Include(r => r.PurchaseInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .FirstAsync(r => r.Id == id, ct);

        return _mapper.Map<PurchaseReturnDto>(purchaseReturn);
    }
}
