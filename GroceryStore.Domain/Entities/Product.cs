using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

public class Product : BaseAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string? Description { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public int UnitId { get; set; }
    public UnitOfMeasure Unit { get; set; } = null!;

    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }

    public decimal CurrentStock { get; set; }
    public decimal MinimumStock { get; set; }

    /// <summary>Optional expiry date for perishable products. Null means the product doesn't expire (e.g. cleaning supplies).</summary>
    public DateTime? ExpiryDate { get; set; }

    public string? ImagePath { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<PurchaseInvoiceItem> PurchaseInvoiceItems { get; set; } = new List<PurchaseInvoiceItem>();
    public ICollection<SalesInvoiceItem> SalesInvoiceItems { get; set; } = new List<SalesInvoiceItem>();
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();

    public bool IsLowStock => CurrentStock <= MinimumStock;

    /// <summary>True once the expiry date has passed. Always false for non-expiring products (ExpiryDate == null).</summary>
    public bool IsExpired => ExpiryDate.HasValue && ExpiryDate.Value.Date < DateTime.Today;

    /// <summary>True when within the "near expiry" warning window (see NearExpiryWindowDays) but not yet expired.</summary>
    public bool IsNearExpiry => ExpiryDate.HasValue && !IsExpired
        && ExpiryDate.Value.Date <= DateTime.Today.AddDays(NearExpiryWindowDays);

    /// <summary>Days before ExpiryDate a product is flagged as "near expiry". Kept as a constant for simplicity
    /// (see RolePermissions-style comments elsewhere in the codebase for the same design tradeoff).</summary>
    public const int NearExpiryWindowDays = 7;
}
