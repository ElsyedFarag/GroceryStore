using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

public class SalesReturn : BaseAuditableEntity
{
    public string ReturnNumber { get; set; } = string.Empty;

    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;

    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public decimal TotalAmount { get; set; }

    /// <summary>The cashier shift this return was processed under, if shift tracking is in use.</summary>
    public int? ShiftId { get; set; }
    public Shift? Shift { get; set; }

    public ICollection<SalesReturnItem> Items { get; set; } = new List<SalesReturnItem>();
}

public class SalesReturnItem : BaseEntity
{
    public int SalesReturnId { get; set; }
    public SalesReturn SalesReturn { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Total => Quantity * Price;
}
