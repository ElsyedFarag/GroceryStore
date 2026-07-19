using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// Tracks loyalty points for a customer. Persists balance and enables/disables the program per-customer.
/// Points are earned on every sale and can be redeemed as a discount on future purchases.
/// </summary>
public class LoyaltyAccount : BaseAuditableEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    /// <summary>Total points balance (earned - redeemed).</summary>
    public decimal PointsBalance { get; set; }

    /// <summary>If false, customer won't earn or redeem points.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Date the account was created.</summary>
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optional expiry date for points; null = never expire.</summary>
    public DateTime? PointsExpiryDate { get; set; }

    public ICollection<LoyaltyTransaction> Transactions { get; set; } = new List<LoyaltyTransaction>();
}

/// <summary>
/// Log entry for every points earn/redeem action. Enables audit trail and per-customer reporting.
/// </summary>
public class LoyaltyTransaction : BaseEntity
{
    public int LoyaltyAccountId { get; set; }
    public LoyaltyAccount LoyaltyAccount { get; set; } = null!;

    /// <summary>Positive = earned, negative = redeemed.</summary>
    public decimal PointsAmount { get; set; }

    /// <summary>Why the points changed: "Sale", "Redemption", "Adjustment", "Expiry".</summary>
    public string TransactionType { get; set; } = string.Empty; // "Sale" | "Redemption" | "Adjustment" | "Expiry"

    /// <summary>The sales invoice that triggered the earn (null if manual adjustment or redemption).</summary>
    public int? SalesInvoiceId { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}
