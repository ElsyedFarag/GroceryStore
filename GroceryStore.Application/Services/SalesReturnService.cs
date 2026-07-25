using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class SalesReturnService : ISalesReturnService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly ILoyaltyService _loyaltyService;

    public SalesReturnService(IUnitOfWork uow, IMapper mapper, ILoyaltyService loyaltyService)
    {
        _uow = uow;
        _mapper = mapper;
        _loyaltyService = loyaltyService;
    }

    public async Task<Result<SalesReturnDto>> CreateAsync(CreateSalesReturnDto dto, string? createdByUserId, CancellationToken ct = default)
    {
        var numberTaken = await _uow.SalesReturns.ExistsAsync(r => r.ReturnNumber == dto.ReturnNumber, ct);
        if (numberTaken)
            return Result<SalesReturnDto>.Failure("يوجد مرتجع بنفس هذا الرقم بالفعل.");

        var invoice = await _uow.SalesInvoices.Query()
            .Include(s => s.Items)
            .Include(s => s.Returns).ThenInclude(r => r.Items)
            .FirstOrDefaultAsync(s => s.Id == dto.SalesInvoiceId, ct);

        if (invoice is null)
            return Result<SalesReturnDto>.Failure("فاتورة البيع غير موجودة.");

        if (invoice.Status != InvoiceStatus.Approved)
            return Result<SalesReturnDto>.Failure("يمكن إرجاع أصناف من فاتورة بيع مكتملة فقط.");

        // Base-unit quantity already returned in *previous* returns of this invoice, per product.
        // SalesReturnItem.Quantity is always stored in the product's base unit (it's what actually
        // moves Product.CurrentStock), so this is directly comparable to SalesInvoiceItem.BaseQuantity.
        var alreadyReturnedBaseQtyByProduct = invoice.Returns
            .SelectMany(r => r.Items)
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        // Resolve each requested return line against the specific invoice line it corresponds to
        // (same product AND same unit it was actually sold in), instead of blindly matching by
        // ProductId — a product can legitimately appear on more than one line of the same invoice
        // (e.g. sold once by the piece and once by the carton).
        var resolved = new List<(SalesInvoiceItemInputDto Input, SalesInvoiceItem InvoiceLine, decimal BaseQuantity)>();
        foreach (var line in dto.Items)
        {
            if (line.Quantity <= 0)
                return Result<SalesReturnDto>.Failure($"كمية إرجاع المنتج {line.ProductId} يجب أن تكون أكبر من صفر.");

            var candidateLines = invoice.Items.Where(i => i.ProductId == line.ProductId).ToList();
            if (candidateLines.Count == 0)
                return Result<SalesReturnDto>.Failure($"المنتج {line.ProductId} غير موجود في هذه الفاتورة.");

            var invoiceLine = candidateLines.Count == 1
                ? candidateLines[0]
                : candidateLines.FirstOrDefault(i => i.UnitId == line.UnitId);

            if (invoiceLine is null)
                return Result<SalesReturnDto>.Failure($"لم يُبع المنتج {line.ProductId} بهذه الوحدة في هذه الفاتورة؛ الرجاء اختيار نفس الوحدة التي بيع بها.");

            resolved.Add((line, invoiceLine, line.Quantity * invoiceLine.ConversionFactor));
        }

        // Validate against remaining (base-unit) quantity: sold minus already returned minus
        // what's being returned across this same request (in case the same line is split twice).
        var requestedBaseQtyByProduct = new Dictionary<int, decimal>();
        foreach (var r in resolved)
        {
            var soldBaseQty = invoice.Items.Where(i => i.ProductId == r.InvoiceLine.ProductId).Sum(i => i.BaseQuantity);
            var alreadyReturned = alreadyReturnedBaseQtyByProduct.GetValueOrDefault(r.InvoiceLine.ProductId);
            requestedBaseQtyByProduct.TryGetValue(r.InvoiceLine.ProductId, out var requestedSoFar);
            var remaining = soldBaseQty - alreadyReturned - requestedSoFar;

            if (r.BaseQuantity > remaining)
                return Result<SalesReturnDto>.Failure($"لا يمكن إرجاع هذه الكمية من المنتج {r.InvoiceLine.ProductId}؛ المتبقي القابل للإرجاع هو {remaining} (بالوحدة الأساسية) فقط بعد خصم أي مرتجعات سابقة.");

            requestedBaseQtyByProduct[r.InvoiceLine.ProductId] = requestedSoFar + r.BaseQuantity;
        }

        // Refund at the price actually charged on the original invoice line, not the current selling price.
        var total = resolved.Sum(r => r.InvoiceLine.Price * r.Input.Quantity);

        var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
        if (cashBox is null)
            return Result<SalesReturnDto>.Failure("لا يوجد درج مفتوح. افتح الدرج قبل تنفيذ المرتجعات.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var shift = createdByUserId is null ? null : await _uow.Shifts.Query()
                .FirstOrDefaultAsync(s => s.CashierId == createdByUserId && s.Status == ShiftStatus.Open, ct);

            var salesReturn = new SalesReturn
            {
                ReturnNumber = dto.ReturnNumber,
                SalesInvoiceId = dto.SalesInvoiceId,
                Date = dto.Date,
                Notes = dto.Notes,
                TotalAmount = total,
                ShiftId = shift?.Id,
                // Quantity is stored in the product's base unit (matches Product.CurrentStock),
                // converted from whatever unit the customer actually returned it in.
                Items = resolved.Select(r => new SalesReturnItem
                {
                    ProductId = r.InvoiceLine.ProductId,
                    Quantity = r.BaseQuantity,
                    Price = r.InvoiceLine.ConversionFactor == 0 ? r.InvoiceLine.Price : r.InvoiceLine.Price / r.InvoiceLine.ConversionFactor
                }).ToList()
            };

            await _uow.SalesReturns.AddAsync(salesReturn, ct);
            await _uow.SaveChangesAsync(ct); // flush so salesReturn.Id is available for ledger references

            foreach (var r in resolved)
            {
                var product = await _uow.Products.GetByIdAsync(r.InvoiceLine.ProductId, ct)
                    ?? throw new InvalidOperationException($"المنتج {r.InvoiceLine.ProductId} غير موجود أثناء تنفيذ المرتجع.");

                product.CurrentStock += r.BaseQuantity; // restore inventory, in base units
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.SaleReturn,
                    QuantityChange = r.BaseQuantity,
                    StockBalanceAfter = product.CurrentStock,
                    ReferenceType = nameof(SalesReturn),
                    ReferenceId = salesReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            // If the sale was on a customer's account, reduce what they owe first;
            // any excess (they'd already paid it) is refunded as cash out.
            decimal cashRefund = total;
            if (invoice.CustomerId.HasValue)
            {
                var customer = await _uow.Customers.GetByIdAsync(invoice.CustomerId.Value, ct)
                    ?? throw new InvalidOperationException("العميل غير موجود أثناء تنفيذ المرتجع.");

                var reduceDebt = Math.Min(total, customer.CurrentBalance);
                customer.CurrentBalance -= reduceDebt;
                _uow.Customers.Update(customer);
                cashRefund = total - reduceDebt;

                // Claw back the proportional loyalty points earned on the original sale, so a
                // buy-then-return cycle can't be used to farm points for free.
                await _loyaltyService.ReverseEarnedPointsForReturnAsync(customer.Id, invoice.Id, total, invoice.TotalAmount, ct);
            }

            if (cashRefund > 0)
            {
                cashBox.CurrentBalance -= cashRefund;
                _uow.CashBoxes.Update(cashBox);

                await _uow.CashTransactions.AddAsync(new CashTransaction
                {
                    CashBoxId = cashBox.Id,
                    Type = CashTransactionType.Expense,
                    Source = CashTransactionSource.SaleReturn,
                    Amount = cashRefund,
                    ReferenceType = nameof(SalesReturn),
                    ReferenceId = salesReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            await _uow.CommitTransactionAsync(ct);

            return Result<SalesReturnDto>.Success(await LoadDtoAsync(salesReturn.Id, ct));
        }
        catch (DbUpdateConcurrencyException)
        {
            await _uow.RollbackTransactionAsync(ct);
            return Result<SalesReturnDto>.Failure("تم تعديل كمية أحد المنتجات في نفس اللحظة من عملية أخرى. الرجاء إعادة المحاولة.");
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    public async Task<SalesReturnDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var salesReturn = await _uow.SalesReturns.Query()
            .Include(r => r.SalesInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        return salesReturn is null ? null : _mapper.Map<SalesReturnDto>(salesReturn);
    }

    public async Task<PagedResult<SalesReturnDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
    {
        var query = _uow.SalesReturns.Query()
            .Include(r => r.SalesInvoice)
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

        return new PagedResult<SalesReturnDto>
        {
            Items = _mapper.Map<List<SalesReturnDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private async Task<SalesReturnDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var salesReturn = await _uow.SalesReturns.Query()
            .Include(r => r.SalesInvoice)
            .Include(r => r.Items).ThenInclude(i => i.Product)
            .FirstAsync(r => r.Id == id, ct);

        return _mapper.Map<SalesReturnDto>(salesReturn);
    }
}
