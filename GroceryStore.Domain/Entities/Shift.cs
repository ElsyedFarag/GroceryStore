using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// A cashier's work session on a specific cash box. All sales/returns processed while the shift
/// is open are stamped with its Id, so takings can be reconciled per cashier per session instead
/// of only at the cash-box level (which only supports one open/close cycle at a time).
/// </summary>
public class Shift : BaseAuditableEntity
{
    /// <summary>FK to ApplicationUser.Id (string), kept as a plain string to avoid a Domain -> Identity dependency.</summary>
    public string CashierId { get; set; } = string.Empty;

    public int CashBoxId { get; set; }
    public CashBox CashBox { get; set; } = null!;

    public ShiftStatus Status { get; set; } = ShiftStatus.Open;

    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    /// <summary>Cash physically placed in the drawer when the shift started.</summary>
    public decimal OpeningCash { get; set; }

    /// <summary>System-calculated cash that should be in the drawer at close time (opening cash + net cash sales during the shift).</summary>
    public decimal ExpectedClosingCash { get; set; }

    /// <summary>Cash actually counted by the cashier at close time.</summary>
    public decimal? CountedClosingCash { get; set; }

    /// <summary>CountedClosingCash - ExpectedClosingCash. Positive = surplus, negative = shortage.</summary>
    public decimal? Variance => CountedClosingCash.HasValue ? CountedClosingCash.Value - ExpectedClosingCash : null;

    public string? OpeningNotes { get; set; }
    public string? ClosingNotes { get; set; }

    public ICollection<SalesInvoice> SalesInvoices { get; set; } = new List<SalesInvoice>();
    public ICollection<SalesReturn> SalesReturns { get; set; } = new List<SalesReturn>();
}
