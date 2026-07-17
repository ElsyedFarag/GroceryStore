using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// A physical stock count session used to reconcile system stock with actual counted stock.
/// </summary>
public class InventoryCount : BaseAuditableEntity
{
    public string CountNumber { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }

    /// <summary>Whether adjustment transactions have been posted for the discrepancies.</summary>
    public bool IsReconciled { get; set; }

    public ICollection<InventoryCountItem> Items { get; set; } = new List<InventoryCountItem>();
}

public class InventoryCountItem : BaseEntity
{
    public int InventoryCountId { get; set; }
    public InventoryCount InventoryCount { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public decimal SystemQuantity { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal Difference => CountedQuantity - SystemQuantity;
}
