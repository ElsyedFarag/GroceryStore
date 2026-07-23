using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Web.Authorization;

/// <summary>
/// PermissionAuthorizationHandler runs on essentially every request (often several times per page —
/// _Layout alone checks half a dozen permissions to decide what to show in the nav), so it can't
/// afford a DB round-trip per check. This singleton loads the full role→permission map from
/// IRolePermissionService once and keeps it in memory; RolePermissionsController calls Invalidate()
/// after saving changes so the very next request picks up the new grants (no stale-cache window
/// beyond "the save that just happened").
/// </summary>
public interface IRolePermissionCache
{
    Task<bool> RoleHasPermissionAsync(string role, string permission, CancellationToken ct = default);
    void Invalidate();
}

public class RolePermissionCache : IRolePermissionCache
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, string[]>? _cached;

    public RolePermissionCache(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<bool> RoleHasPermissionAsync(string role, string permission, CancellationToken ct = default)
    {
        var map = await GetMapAsync(ct);
        return map.TryGetValue(role, out var permissions) && permissions.Contains(permission);
    }

    public void Invalidate()
    {
        _cached = null;
    }

    private async Task<Dictionary<string, string[]>> GetMapAsync(CancellationToken ct)
    {
        var snapshot = _cached;
        if (snapshot is not null) return snapshot;

        await _lock.WaitAsync(ct);
        try
        {
            // Re-check: another request may have already rebuilt it while we waited for the lock.
            if (_cached is not null) return _cached;

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IRolePermissionService>();
            var fresh = await service.GetAllAsync(ct);

            _cached = fresh.ToDictionary(kv => kv.Key, kv => kv.Value);
            return _cached;
        }
        finally
        {
            _lock.Release();
        }
    }
}
