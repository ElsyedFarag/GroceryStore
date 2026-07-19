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
            return Result<PurchaseReturnDto>.Failure("A return with this number already exists.");

        var invoice = await _uow.PurchaseInvoices.Query()
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == dto.PurchaseInvoiceId, ct);

        if (invoice is null)
            return Result<PurchaseReturnDto>.Failure("Purchase invoice not found.");

        if (invoice.Status != InvoiceStatus.Approved)
            return Result<PurchaseReturnDto>.Failure("Only items from an approved invoice can be returned.");

        // Validate each returned line doesn't exceed what was purchased on that invoice.
        foreach (var line in dto.Items)
        {
            if (line.Quantity <= 0)
                return Result<PurchaseReturnDto>.Failure($"Return quantity for product {line.ProductId} must be greater than zero.");

            var purchasedQty = invoice.Items.Where(i => i.ProductId == line.ProductId).Sum(i => i.Quantity);
            if (line.Quantity > purchasedQty)
                return Result<PurchaseReturnDto>.Failure($"Cannot return {line.Quantity} of product {line.ProductId}; only {purchasedQty} was purchased on this invoice.");
        }

        var total = dto.Items.Sum(i => i.Quantity * i.UnitPrice);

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
                Items = dto.Items.Select(i => new PurchaseReturnItem
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice
                }).ToList()
            };

            await _uow.PurchaseReturns.AddAsync(purchaseReturn, ct);
            await _uow.SaveChangesAsync(ct); // flush so purchaseReturn.Id is available for ledger references

            foreach (var line in dto.Items)
            {
                var product = await _uow.Products.GetByIdAsync(line.ProductId, ct)
                    ?? throw new InvalidOperationException($"Product {line.ProductId} not found during return.");

                product.CurrentStock -= line.Quantity;
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.PurchaseReturn,
                    QuantityChange = -line.Quantity,
                    StockBalanceAfter = product.CurrentStock,
                    ReferenceType = nameof(PurchaseReturn),
                    ReferenceId = purchaseReturn.Id,
                    CreatedBy = createdByUserId
                }, ct);
            }

            var supplier = await _uow.Suppliers.GetByIdAsync(invoice.SupplierId, ct)
                ?? throw new InvalidOperationException("Supplier not found during return.");
            supplier.CurrentBalance -= total;
            _uow.Suppliers.Update(supplier);

            await _uow.CommitTransactionAsync(ct);

            return Result<PurchaseReturnDto>.Success(await LoadDtoAsync(purchaseReturn.Id, ct));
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
