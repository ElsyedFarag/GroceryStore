using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

public class CashBox : BaseAuditableEntity
{
    public string Name { get; set; } = "Main Cash Box";
    public decimal OpeningBalance { get; set; }
    public decimal CurrentBalance { get; set; }
    public DateTime? LastClosedAt { get; set; }

    public ICollection<CashTransaction> Transactions { get; set; } = new List<CashTransaction>();
}

public class CashTransaction : BaseEntity
{
    public int CashBoxId { get; set; }
    public CashBox CashBox { get; set; } = null!;

    public CashTransactionType Type { get; set; }
    public CashTransactionSource Source { get; set; }

    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;

    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
}
