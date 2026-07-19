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
            return Result<PurchaseInvoiceDto>.Failure("An invoice with this number already exists.");

        var supplier = await _uow.Suppliers.GetByIdAsync(dto.SupplierId, ct);
        if (supplier is null)
            return Result<PurchaseInvoiceDto>.Failure("Supplier not found.");

        var productIds = dto.Items.Select(i => i.ProductId).Distinct().ToList();
        var productCount = await _uow.Products.Query().CountAsync(p => productIds.Contains(p.Id), ct);
        if (productCount != productIds.Count)
            return Result<PurchaseInvoiceDto>.Failure("One or more products in the invoice could not be found.");

        if (dto.Items.Any(i => i.Quantity <= 0 || i.UnitPrice < 0))
            return Result<PurchaseInvoiceDto>.Failure("Each item must have a positive quantity and a non-negative unit price.");

        var total = dto.Items.Sum(i => i.Quantity * i.UnitPrice);
        if (dto.PaidAmount < 0)
            return Result<PurchaseInvoiceDto>.Failure("Paid amount cannot be negative.");
        if (dto.PaidAmount > total)
            return Result<PurchaseInvoiceDto>.Failure("Paid amount cannot exceed the invoice total.");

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
            Items = dto.Items.Select(i => new PurchaseInvoiceItem
            {
                ProductId = i.ProductId,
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
            return Result<PurchaseInvoiceDto>.Failure("Purchase invoice not found.");

        if (invoice.Status != InvoiceStatus.Draft)
            return Result<PurchaseInvoiceDto>.Failure($"Only draft invoices can be approved. This invoice is '{invoice.Status}'.");

        var supplier = await _uow.Suppliers.GetByIdAsync(invoice.SupplierId, ct);
        if (supplier is null)
            return Result<PurchaseInvoiceDto>.Failure("Supplier not found.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            // 1. Increase stock + write an InventoryTransaction per line.
            foreach (var item in invoice.Items)
            {
                var product = await _uow.Products.GetByIdAsync(item.ProductId, ct)
                    ?? throw new InvalidOperationException($"Product {item.ProductId} not found during approval.");

                product.CurrentStock += item.Quantity;
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.Purchase,
                    QuantityChange = item.Quantity,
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
                    throw new InvalidOperationException("No cash box is open; cannot record the paid amount.");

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
            return Result.Failure("Purchase invoice not found.");

        if (invoice.Status == InvoiceStatus.Approved)
            return Result.Failure("Approved invoices cannot be cancelled directly. Create a Purchase Return instead.");

        invoice.Status = InvoiceStatus.Cancelled;
        _uow.PurchaseInvoices.Update(invoice);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<PurchaseInvoiceDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var invoice = await _uow.PurchaseInvoices.Query()
            .Include(p => p.Supplier)
            .Include(p => p.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        return invoice is null ? null : _mapper.Map<PurchaseInvoiceDto>(invoice);
    }

    public async Task<PagedResult<PurchaseInvoiceDto>> SearchAsync(PagedRequest request, int? supplierId = null, CancellationToken ct = default)
    {
        var query = _uow.PurchaseInvoices.Query()
            .Include(p => p.Supplier)
            .Include(p => p.Items).ThenInclude(i => i.Product)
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
            .Include(p => p.Supplier)
            .Include(p => p.Items).ThenInclude(i => i.Product)
            .FirstAsync(p => p.Id == id, ct);

        return _mapper.Map<PurchaseInvoiceDto>(invoice);
    }
}
