using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface IInventoryService
{
    Task<IReadOnlyList<StockInquiryDto>> GetStockInquiryAsync(string? searchTerm = null, CancellationToken ct = default);
    Task<IReadOnlyList<StockInquiryDto>> GetLowStockAsync(CancellationToken ct = default);
    Task<PagedResult<InventoryTransactionDto>> GetTransactionHistoryAsync(PagedRequest request, int? productId = null, CancellationToken ct = default);

    /// <summary>Manual stock correction (breakage, spoilage, found stock). Writes an Adjustment InventoryTransaction.</summary>
    Task<Result> AdjustStockAsync(StockAdjustmentDto dto, string? adjustedByUserId, CancellationToken ct = default);

    /// <summary>Starts a physical count session, pre-filled with each product's current system quantity.</summary>
    Task<Result<InventoryCountDto>> StartCountAsync(CreateInventoryCountDto dto, CancellationToken ct = default);

    /// <summary>Records the counted quantities against an open count session (does not yet post adjustments).</summary>
    Task<Result<InventoryCountDto>> SubmitCountedQuantitiesAsync(SubmitCountedQuantitiesDto dto, CancellationToken ct = default);

    /// <summary>
    /// Reconciles a submitted count: for every item with a non-zero difference, posts an
    /// Adjustment InventoryTransaction and updates Product.CurrentStock, then marks the count reconciled.
    /// </summary>
    Task<Result<InventoryCountDto>> ReconcileCountAsync(int inventoryCountId, string? reconciledByUserId, CancellationToken ct = default);

    Task<InventoryCountDto?> GetCountByIdAsync(int id, CancellationToken ct = default);
}
