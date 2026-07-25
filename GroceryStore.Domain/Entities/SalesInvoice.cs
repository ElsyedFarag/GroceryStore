using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

public class SalesInvoice : BaseAuditableEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public DateTime Date { get; set; } = DateTime.UtcNow;

    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }

    /// <summary>
    /// The portion of TotalAmount that is VAT, for the legally-required tax breakdown on the
    /// printed/emailed invoice. Selling prices are treated as VAT-inclusive (what the customer
    /// actually pays doesn't change), so this is the embedded tax extracted from the taxable
    /// lines - see SalesInvoiceService.CheckoutAsync for the calculation. Zero when VAT is
    /// disabled in Settings, or when every line item is marked non-taxable.
    /// </summary>
    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount => TotalAmount - PaidAmount;

    public PaymentMethod PaymentMethod { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    /// <summary>
    /// Egyptian Tax Authority (ETA) e-invoice submission status. Always NotSubmitted for now -
    /// this app doesn't call the ETA API yet. Reserved for when real ETA API credentials are
    /// available (see the "Network" tab in Settings for how this fits alongside remote access).
    /// </summary>
    public EInvoiceStatus EInvoiceStatus { get; set; } = EInvoiceStatus.NotSubmitted;

    /// <summary>The UUID/document ID ETA returns once this invoice is actually submitted. Null until then.</summary>
    public string? EInvoiceUuid { get; set; }

    /// <summary>User (cashier) who processed the sale. FK to ApplicationUser.Id (string) kept as string to avoid a Domain -> Identity dependency.</summary>
    public string? CashierId { get; set; }

    /// <summary>The cashier shift this sale was processed under, if shift tracking is in use.</summary>
    public int? ShiftId { get; set; }
    public Shift? Shift { get; set; }

    public ICollection<SalesInvoiceItem> Items { get; set; } = new List<SalesInvoiceItem>();
    public ICollection<SalesReturn> Returns { get; set; } = new List<SalesReturn>();
}

public class SalesInvoiceItem : BaseEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>The unit this line was sold in (e.g. "Carton"). Null means the product's base unit.</summary>
    public int? UnitId { get; set; }
    public UnitOfMeasure? Unit { get; set; }

    /// <summary>Snapshot of how many base units one of Unit equals, taken at sale time (1 when UnitId is null).</summary>
    public decimal ConversionFactor { get; set; } = 1;

    /// <summary>Quantity as entered, in Unit (e.g. "2 cartons").</summary>
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Discount { get; set; }
    public decimal Total => (Quantity * Price) - Discount;

    /// <summary>Quantity converted to the product's base unit — what actually gets deducted from Product.CurrentStock.</summary>
    public decimal BaseQuantity => Quantity * ConversionFactor;
}
