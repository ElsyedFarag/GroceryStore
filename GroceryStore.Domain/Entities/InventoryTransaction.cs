using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// Immutable ledger entry recorded for every stock movement (purchase, sale, returns, adjustments).
/// This is the single source of truth used to reconstruct Product.CurrentStock if ever needed.
/// </summary>
public class InventoryTransaction : BaseEntity
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public InventoryTransactionType Type { get; set; }

    /// <summary>Positive = stock in, negative = stock out.</summary>
    public decimal QuantityChange { get; set; }

    public decimal StockBalanceAfter { get; set; }

    public DateTime Date { get; set; } = DateTime.UtcNow;

    /// <summary>Reference to the source document (e.g. "PurchaseInvoice:123", "SalesInvoice:45").</summary>
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }

    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
}
