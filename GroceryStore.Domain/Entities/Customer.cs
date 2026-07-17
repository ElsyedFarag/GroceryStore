using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

public class Customer : BaseAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }

    /// <summary>Positive balance = customer owes the store.</summary>
    public decimal CurrentBalance { get; set; }

    public ICollection<SalesInvoice> SalesInvoices { get; set; } = new List<SalesInvoice>();
    public ICollection<CustomerPayment> Payments { get; set; } = new List<CustomerPayment>();
}
