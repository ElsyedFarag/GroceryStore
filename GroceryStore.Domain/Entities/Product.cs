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

    /// <summary>
    /// Whether this product is subject to VAT. Defaults to true; set to false for items that are
    /// VAT-exempt or zero-rated under Egyptian tax rules (e.g. certain basic foodstuffs). Used by
    /// SalesInvoiceService to work out how much of an invoice's (VAT-inclusive) total is tax.
    /// </summary>
    public bool IsTaxable { get; set; } = true;

    /// <summary>
    /// True for products sold by weight (produce, cheese, meat, ...) rather than by the piece.
    /// When true, Barcode holds a short internal item code (typically 5 digits) instead of a
    /// full scannable code: the scale/POS embeds the weight into a generated EAN-13 barcode at
    /// sale time (see IWeightBarcodeService), so SellingPrice is interpreted as a price per unit
    /// of Unit (e.g. per kg) rather than a price per piece.
    /// </summary>
    public bool IsSoldByWeight { get; set; } = false;

    /// <summary>Supplier to reorder this product from when it hits its reorder point (MinimumStock). Optional.</summary>
    public int? PreferredSupplierId { get; set; }
    public Supplier? PreferredSupplier { get; set; }

    /// <summary>Extra units this product can be bought/sold in (e.g. "Carton" alongside the base "Piece"), each with its own conversion factor. Stock (CurrentStock) is always kept in the base Unit above.</summary>
    public ICollection<ProductUnit> ProductUnits { get; set; } = new List<ProductUnit>();

    public ICollection<PurchaseInvoiceItem> PurchaseInvoiceItems { get; set; } = new List<PurchaseInvoiceItem>();
    public ICollection<SalesInvoiceItem> SalesInvoiceItems { get; set; } = new List<SalesInvoiceItem>();
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
    public ICollection<ProductDiscount> Discounts { get; set; } = new List<ProductDiscount>();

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
