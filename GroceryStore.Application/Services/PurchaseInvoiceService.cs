using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class PurchaseInvoiceService : IPurchaseInvoiceService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public PurchaseInvoiceService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<Result<PurchaseInvoiceDto>> CreateAsync(CreatePurchaseInvoiceDto dto, CancellationToken ct = default)
    {
        var numberTaken = await _uow.PurchaseInvoices.ExistsAsync(p => p.InvoiceNumber == dto.InvoiceNumber, ct);
        if (numberTaken)
            return Result<PurchaseInvoiceDto>.Failure("توجد فاتورة بنفس هذا الرقم بالفعل.");

        var supplier = await _uow.Suppliers.GetByIdAsync(dto.SupplierId, ct);
        if (supplier is null)
            return Result<PurchaseInvoiceDto>.Failure("المورد غير موجود.");

        var productIds = dto.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _uow.Products.Query()
            .Include(p => p.ProductUnits)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != productIds.Count)
            return Result<PurchaseInvoiceDto>.Failure("واحد أو أكثر من المنتجات في الفاتورة غير موجود.");

        if (dto.Items.Any(i => i.Quantity <= 0 || i.UnitPrice < 0))
            return Result<PurchaseInvoiceDto>.Failure("يجب أن يكون لكل صنف كمية موجبة وسعر وحدة غير سالب.");

        // Resolve the unit each line was entered in: null/base UnitId → base unit (factor 1);
        // otherwise it must match one of the product's configured extra units (e.g. "Carton").
        var resolvedItems = new List<(int ProductId, int? UnitId, decimal Factor, decimal Quantity, decimal UnitPrice)>();
        foreach (var item in dto.Items)
        {
            var product = products[item.ProductId];
            if (item.UnitId is null || item.UnitId == product.UnitId)
            {
                resolvedItems.Add((item.ProductId, null, 1m, item.Quantity, item.UnitPrice));
                continue;
            }

            var productUnit = product.ProductUnits.FirstOrDefault(pu => pu.UnitId == item.UnitId);
            if (productUnit is null)
                return Result<PurchaseInvoiceDto>.Failure($"الوحدة المختارة غير معرّفة لهذا المنتج: '{product.Name}'.");

            resolvedItems.Add((item.ProductId, item.UnitId, productUnit.ConversionFactor, item.Quantity, item.UnitPrice));
        }

        var total = resolvedItems.Sum(i => i.Quantity * i.UnitPrice);
        if (dto.PaidAmount < 0)
            return Result<PurchaseInvoiceDto>.Failure("المبلغ المدفوع لا يمكن أن يكون سالباً.");
        if (dto.PaidAmount > total)
            return Result<PurchaseInvoiceDto>.Failure("المبلغ المدفوع لا يمكن أن يتجاوز إجمالي الفاتورة.");

        var invoice = new PurchaseInvoice
        {
            InvoiceNumber = dto.InvoiceNumber,
            SupplierId = dto.SupplierId,
            Date = dto.Date,
            Notes = dto.Notes,
            TotalAmount = total,
            PaidAmount = dto.PaidAmount,
            PaymentMethod = dto.PaymentMethod,
            Status = InvoiceStatus.Draft,
            Items = resolvedItems.Select(i => new PurchaseInvoiceItem
            {
                ProductId = i.ProductId,
                UnitId = i.UnitId,
                ConversionFactor = i.Factor,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        await _uow.PurchaseInvoices.AddAsync(invoice, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<PurchaseInvoiceDto>.Success(await LoadDtoAsync(invoice.Id, ct));
    }

    public async Task<Result<PurchaseInvoiceDto>> ApproveAsync(int invoiceId, string? approvedByUserId, CancellationToken ct = default)
    {
        var invoice = await _uow.PurchaseInvoices.Query()
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == invoiceId, ct);

        if (invoice is null)
            return Result<PurchaseInvoiceDto>.Failure("فاتورة الشراء غير موجودة.");

        if (invoice.Status != InvoiceStatus.Draft)
            return Result<PurchaseInvoiceDto>.Failure($"يمكن اعتماد الفواتير في حالة المسودة فقط. حالة هذه الفاتورة: '{invoice.Status}'.");

        var supplier = await _uow.Suppliers.GetByIdAsync(invoice.SupplierId, ct);
        if (supplier is null)
            return Result<PurchaseInvoiceDto>.Failure("المورد غير موجود.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            // 1. Increase stock + write an InventoryTransaction per line.
            foreach (var item in invoice.Items)
            {
                var product = await _uow.Products.GetByIdAsync(item.ProductId, ct)
                    ?? throw new InvalidOperationException($"المنتج {item.ProductId} غير موجود أثناء الاعتماد.");

                product.CurrentStock += item.BaseQuantity;
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.Purchase,
                    QuantityChange = item.BaseQuantity,
                    StockBalanceAfter = product.CurrentStock,
                    ReferenceType = nameof(PurchaseInvoice),
                    ReferenceId = invoice.Id,
                    CreatedBy = approvedByUserId
                }, ct);
            }

            // 2. Update supplier balance by the unpaid remainder.
            supplier.CurrentBalance += invoice.RemainingAmount;
            _uow.Suppliers.Update(supplier);

            // 3. If anything was paid immediately, record a cash-out transaction.
            if (invoice.PaidAmount > 0)
            {
                var cashBox = await _uow.CashBoxes.Query().FirstOrDefaultAsync(ct);
                if (cashBox is null)
                    throw new InvalidOperationException("لا يوجد درج مفتوح؛ لا يمكن تسجيل المبلغ المدفوع.");

                cashBox.CurrentBalance -= invoice.PaidAmount;
                _uow.CashBoxes.Update(cashBox);

                await _uow.CashTransactions.AddAsync(new CashTransaction
                {
                    CashBoxId = cashBox.Id,
                    Type = CashTransactionType.Expense,
                    Source = CashTransactionSource.Purchase,
                    Amount = invoice.PaidAmount,
                    ReferenceType = nameof(PurchaseInvoice),
                    ReferenceId = invoice.Id,
                    CreatedBy = approvedByUserId
                }, ct);
            }

            invoice.Status = InvoiceStatus.Approved;
            _uow.PurchaseInvoices.Update(invoice);

            await _uow.CommitTransactionAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await _uow.RollbackTransactionAsync(ct);
            return Result<PurchaseInvoiceDto>.Failure("تم تعديل كمية أحد المنتجات في نفس اللحظة من عملية أخرى. الرجاء إعادة المحاولة.");
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }

        return Result<PurchaseInvoiceDto>.Success(await LoadDtoAsync(invoice.Id, ct));
    }

    public async Task<Result> CancelAsync(int invoiceId, CancellationToken ct = default)
    {
        var invoice = await _uow.PurchaseInvoices.GetByIdAsync(invoiceId, ct);
        if (invoice is null)
            return Result.Failure("فاتورة الشراء غير موجودة.");

        if (invoice.Status == InvoiceStatus.Approved)
            return Result.Failure("لا يمكن إلغاء الفواتير المعتمدة مباشرة. أنشئ مرتجع شراء بدلاً من ذلك.");

        invoice.Status = InvoiceStatus.Cancelled;
        _uow.PurchaseInvoices.Update(invoice);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<PurchaseInvoiceDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var invoice = await _uow.PurchaseInvoices.Query()
            .IgnoreQueryFilters() // show the real historical Product/Unit/Supplier even if later soft-deleted
            .Include(p => p.Supplier)
            .Include(p => p.Items).ThenInclude(i => i.Product).ThenInclude(pr => pr.Unit)
            .Include(p => p.Items).ThenInclude(i => i.Unit)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        return invoice is null ? null : _mapper.Map<PurchaseInvoiceDto>(invoice);
    }

    public async Task<PagedResult<PurchaseInvoiceDto>> SearchAsync(PagedRequest request, int? supplierId = null, CancellationToken ct = default)
    {
        var query = _uow.PurchaseInvoices.Query()
            .IgnoreQueryFilters() // same reasoning as GetByIdAsync above
            .Include(p => p.Supplier)
            .Include(p => p.Items).ThenInclude(i => i.Product).ThenInclude(pr => pr.Unit)
            .Include(p => p.Items).ThenInclude(i => i.Unit)
            .AsQueryable();

        if (supplierId.HasValue)
            query = query.Where(p => p.SupplierId == supplierId.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            query = query.Where(p => p.InvoiceNumber.Contains(request.SearchTerm));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<PurchaseInvoiceDto>
        {
            Items = _mapper.Map<List<PurchaseInvoiceDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private async Task<PurchaseInvoiceDto> LoadDtoAsync(int id, CancellationToken ct)
    {
        var invoice = await _uow.PurchaseInvoices.Query()
            .IgnoreQueryFilters()
            .Include(p => p.Supplier)
            .Include(p => p.Items).ThenInclude(i => i.Product).ThenInclude(pr => pr.Unit)
            .Include(p => p.Items).ThenInclude(i => i.Unit)
            .FirstAsync(p => p.Id == id, ct);

        return _mapper.Map<PurchaseInvoiceDto>(invoice);
    }
}
