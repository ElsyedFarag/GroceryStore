using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

/// <summary>A payment made BY the store TO a supplier, reducing the supplier balance owed.</summary>
public class SupplierPayment : BaseAuditableEntity
{
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;

    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}

/// <summary>A payment made BY a customer TO the store, reducing the customer balance owed.</summary>
public class CustomerPayment : BaseAuditableEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}
