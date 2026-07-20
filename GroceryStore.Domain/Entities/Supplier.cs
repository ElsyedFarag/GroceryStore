using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

public class Supplier : BaseAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Email { get; set; }

    /// <summary>Positive balance = store owes the supplier.</summary>
    public decimal CurrentBalance { get; set; }

    public ICollection<PurchaseInvoice> PurchaseInvoices { get; set; } = new List<PurchaseInvoice>();
    public ICollection<SupplierPayment> Payments { get; set; } = new List<SupplierPayment>();

    /// <summary>Products whose reorder point (MinimumStock) alert should point back to this supplier.</summary>
    public ICollection<Product> PreferredForProducts { get; set; } = new List<Product>();
}
