using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> SearchAsync(AuditLogFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogDto>> GetForEntityAsync(string entityName, int entityId, CancellationToken ct = default);

    /// <summary>Distinct entity names seen in the log so far, for the filter dropdown.</summary>
    Task<IReadOnlyList<string>> GetEntityNamesAsync(CancellationToken ct = default);
}
