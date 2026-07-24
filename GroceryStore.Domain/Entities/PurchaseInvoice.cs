using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

public class PurchaseInvoice : BaseAuditableEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;

    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;

    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }

    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount => TotalAmount - PaidAmount;

    public PaymentMethod PaymentMethod { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    public ICollection<PurchaseInvoiceItem> Items { get; set; } = new List<PurchaseInvoiceItem>();
    public ICollection<PurchaseReturn> Returns { get; set; } = new List<PurchaseReturn>();
}

public class PurchaseInvoiceItem : BaseEntity
{
    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>The unit this line was purchased in (e.g. "Carton"). Null means the product's base unit.</summary>
    public int? UnitId { get; set; }
    public UnitOfMeasure? Unit { get; set; }

    /// <summary>Snapshot of how many base units one of Unit equals, taken at invoice time (1 when UnitId is null). Needed so stock is adjusted correctly even if the ProductUnit's factor changes later.</summary>
    public decimal ConversionFactor { get; set; } = 1;

    /// <summary>Quantity as entered, in Unit (e.g. "5 cartons").</summary>
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total => Quantity * UnitPrice;

    /// <summary>Quantity converted to the product's base unit (e.g. "120 pieces") — what actually gets added to Product.CurrentStock.</summary>
    public decimal BaseQuantity => Quantity * ConversionFactor;
}
