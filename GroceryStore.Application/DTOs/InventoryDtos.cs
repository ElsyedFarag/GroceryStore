using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record InventoryTransactionDto(
    int Id,
    int ProductId,
    string ProductName,
    InventoryTransactionType Type,
    decimal QuantityChange,
    decimal StockBalanceAfter,
    DateTime Date,
    string? ReferenceType,
    int? ReferenceId,
    string? Notes);

public record StockInquiryDto(int ProductId, string ProductName, string Barcode, string CategoryName, decimal CurrentStock, decimal MinimumStock, bool IsLowStock);

/// <summary>A manual correction outside the normal purchase/sale flow (breakage, spoilage, found stock, etc.).</summary>
public class StockAdjustmentDto
{
    public int ProductId { get; set; }
    /// <summary>Signed value: positive increases stock, negative decreases it.</summary>
    public decimal QuantityChange { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public record InventoryCountDto(
    int Id,
    string CountNumber,
    DateTime Date,
    string? Notes,
    bool IsReconciled,
    IReadOnlyList<InventoryCountItemDto> Items);

public record InventoryCountItemDto(int ProductId, string ProductName, decimal SystemQuantity, decimal CountedQuantity, decimal Difference);

public class CreateInventoryCountDto
{
    public string CountNumber { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    /// <summary>If empty, every active product is included with its current system quantity pre-filled.</summary>
    public List<int>? ProductIds { get; set; }
}

public class SubmitCountedQuantitiesDto
{
    public int InventoryCountId { get; set; }
    public List<CountedQuantityInputDto> CountedQuantities { get; set; } = new();
}

public class CountedQuantityInputDto
{
    public int ProductId { get; set; }
    public decimal CountedQuantity { get; set; }
}
