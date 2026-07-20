using GroceryStore.Domain.Common;
using GroceryStore.Domain.Enums;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// An immutable record of "who changed what and when". Written automatically by
/// GroceryStoreDbContext for every insert/update/(soft-)delete of an auditable entity,
/// so nothing needs to remember to log anything explicitly. Never updated or deleted itself.
/// </summary>
public class AuditLog : BaseEntity
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>CLR entity name, e.g. "Product", "SalesInvoice".</summary>
    public string EntityName { get; set; } = string.Empty;

    public int EntityId { get; set; }

    /// <summary>A short human-readable label for the record, e.g. the product name, so the log is readable without joins.</summary>
    public string? EntityDisplayName { get; set; }

    public AuditAction Action { get; set; }

    /// <summary>JSON array of {Property, OldValue, NewValue} for changed fields. Null for Created/Deleted (whole entity is the change).</summary>
    public string? Changes { get; set; }

    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string? IpAddress { get; set; }
}
