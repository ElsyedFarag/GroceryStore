using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record AuditLogDto(
    int Id,
    DateTime Timestamp,
    string EntityName,
    int EntityId,
    string? EntityDisplayName,
    AuditAction Action,
    string? Changes,
    string? UserId,
    string? UserName,
    string? IpAddress);

/// <summary>One property change within an AuditLogDto.Changes JSON payload, for display.</summary>
public record AuditChangeDto(string Property, string? OldValue, string? NewValue);

public class AuditLogFilterDto
{
    public string? EntityName { get; set; }
    public string? UserId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 30;
}
