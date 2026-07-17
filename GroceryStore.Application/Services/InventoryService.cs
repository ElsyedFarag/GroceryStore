using AutoMapper;
using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class InventoryService : IInventoryService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public InventoryService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<StockInquiryDto>> GetStockInquiryAsync(string? searchTerm = null, CancellationToken ct = default)
    {
        var query = _uow.Products.Query().Include(p => p.Category).Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(p => p.Name.Contains(searchTerm) || p.Barcode.Contains(searchTerm));

        var products = await query.OrderBy(p => p.Name).ToListAsync(ct);
        return _mapper.Map<List<StockInquiryDto>>(products);
    }

    public async Task<IReadOnlyList<StockInquiryDto>> GetLowStockAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query()
            .Include(p => p.Category)
            .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

        return _mapper.Map<List<StockInquiryDto>>(products);
    }

    public async Task<PagedResult<InventoryTransactionDto>> GetTransactionHistoryAsync(PagedRequest request, int? productId = null, CancellationToken ct = default)
    {
        var query = _uow.InventoryTransactions.Query().Include(t => t.Product).AsQueryable();

        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.Date)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<InventoryTransactionDto>
        {
            Items = _mapper.Map<List<InventoryTransactionDto>>(items),
            TotalCount = total,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    public async Task<Result> AdjustStockAsync(StockAdjustmentDto dto, string? adjustedByUserId, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(dto.ProductId, ct);
        if (product is null)
            return Result.Failure("Product not found.");

        var newStock = product.CurrentStock + dto.QuantityChange;
        if (newStock < 0)
            return Result.Failure($"This adjustment would result in negative stock ({newStock}). Current stock is {product.CurrentStock}.");

        product.CurrentStock = newStock;
        _uow.Products.Update(product);

        await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
        {
            ProductId = product.Id,
            Type = InventoryTransactionType.Adjustment,
            QuantityChange = dto.QuantityChange,
            StockBalanceAfter = newStock,
            Notes = dto.Reason,
            CreatedBy = adjustedByUserId
        }, ct);

        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<InventoryCountDto>> StartCountAsync(CreateInventoryCountDto dto, CancellationToken ct = default)
    {
        var numberTaken = await _uow.InventoryCounts.ExistsAsync(c => c.CountNumber == dto.CountNumber, ct);
        if (numberTaken)
            return Result<InventoryCountDto>.Failure("A count with this number already exists.");

        var productsQuery = _uow.Products.Query().Where(p => p.IsActive);
        if (dto.ProductIds is { Count: > 0 })
            productsQuery = productsQuery.Where(p => dto.ProductIds.Contains(p.Id));

        var products = await productsQuery.ToListAsync(ct);

        var count = new InventoryCount
        {
            CountNumber = dto.CountNumber,
            Date = dto.Date,
            Notes = dto.Notes,
            IsReconciled = false,
            Items = products.Select(p => new InventoryCountItem
            {
                ProductId = p.Id,
                SystemQuantity = p.CurrentStock,
                CountedQuantity = p.CurrentStock // defaults to system quantity until the user submits real counts
            }).ToList()
        };

        await _uow.InventoryCounts.AddAsync(count, ct);
        await _uow.SaveChangesAsync(ct);

        return Result<InventoryCountDto>.Success(await LoadCountDtoAsync(count.Id, ct));
    }

    public async Task<Result<InventoryCountDto>> SubmitCountedQuantitiesAsync(SubmitCountedQuantitiesDto dto, CancellationToken ct = default)
    {
        var count = await _uow.InventoryCounts.Query()
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.Id == dto.InventoryCountId, ct);

        if (count is null)
            return Result<InventoryCountDto>.Failure("Inventory count not found.");

        if (count.IsReconciled)
            return Result<InventoryCountDto>.Failure("This count has already been reconciled and cannot be edited.");

        foreach (var input in dto.CountedQuantities)
        {
            var item = count.Items.FirstOrDefault(i => i.ProductId == input.ProductId);
            if (item is null)
                return Result<InventoryCountDto>.Failure($"Product {input.ProductId} is not part of this count session.");

            item.CountedQuantity = input.CountedQuantity;
        }

        _uow.InventoryCounts.Update(count);
        await _uow.SaveChangesAsync(ct);

        return Result<InventoryCountDto>.Success(await LoadCountDtoAsync(count.Id, ct));
    }

    public async Task<Result<InventoryCountDto>> ReconcileCountAsync(int inventoryCountId, string? reconciledByUserId, CancellationToken ct = default)
    {
        var count = await _uow.InventoryCounts.Query()
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.Id == inventoryCountId, ct);

        if (count is null)
            return Result<InventoryCountDto>.Failure("Inventory count not found.");

        if (count.IsReconciled)
            return Result<InventoryCountDto>.Failure("This count has already been reconciled.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            foreach (var item in count.Items.Where(i => i.Difference != 0))
            {
                var product = await _uow.Products.GetByIdAsync(item.ProductId, ct)
                    ?? throw new InvalidOperationException($"Product {item.ProductId} not found during reconciliation.");

                product.CurrentStock = item.CountedQuantity;
                _uow.Products.Update(product);

                await _uow.InventoryTransactions.AddAsync(new InventoryTransaction
                {
                    ProductId = product.Id,
                    Type = InventoryTransactionType.Adjustment,
                    QuantityChange = item.Difference,
                    StockBalanceAfter = item.CountedQuantity,
                    ReferenceType = nameof(InventoryCount),
                    ReferenceId = count.Id,
                    Notes = $"Physical count reconciliation ({count.CountNumber})",
                    CreatedBy = reconciledByUserId
                }, ct);
            }

            count.IsReconciled = true;
            _uow.InventoryCounts.Update(count);

            await _uow.CommitTransactionAsync(ct);
            return Result<InventoryCountDto>.Success(await LoadCountDtoAsync(count.Id, ct));
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    public async Task<InventoryCountDto?> GetCountByIdAsync(int id, CancellationToken ct = default)
    {
        var count = await _uow.InventoryCounts.Query()
            .Include(c => c.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return count is null ? null : _mapper.Map<InventoryCountDto>(count);
    }

    private async Task<InventoryCountDto> LoadCountDtoAsync(int id, CancellationToken ct)
    {
        var count = await _uow.InventoryCounts.Query()
            .Include(c => c.Items).ThenInclude(i => i.Product)
            .FirstAsync(c => c.Id == id, ct);

        return _mapper.Map<InventoryCountDto>(count);
    }
}
