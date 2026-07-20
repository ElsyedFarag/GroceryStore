using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// A scheduled discount/offer on a product: applies automatically (no manual re-entry) to every
/// sale of the product while "today" falls within [StartDate, EndDate] and IsActive is true.
/// Priced server-side in SalesInvoiceService, never trusting a client-sent price.
/// </summary>
public class ProductDiscount : BaseAuditableEntity
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public DiscountType Type { get; set; }

    /// <summary>Percentage (0-100) or fixed amount off SellingPrice, depending on Type.</summary>
    public decimal Value { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Notes { get; set; }

    /// <summary>True when this offer is currently in effect (schedule window + IsActive), evaluated against today.</summary>
    public bool IsCurrentlyRunning => IsActive && DateTime.Today >= StartDate.Date && DateTime.Today <= EndDate.Date;

    /// <summary>Applies this discount to a base price, floored at zero.</summary>
    public decimal Apply(decimal basePrice)
    {
        var discounted = Type == DiscountType.Percentage
            ? basePrice - basePrice * (Value / 100m)
            : basePrice - Value;

        return discounted < 0 ? 0 : discounted;
    }
}
