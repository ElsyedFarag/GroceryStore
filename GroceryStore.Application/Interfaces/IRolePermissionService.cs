namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Reads and writes the DB-backed role→permission grants (see GroceryStore.Domain.Entities.RolePermission).
/// This is the source of truth for "who can do what"; the catalog of permission *keys* that exist at
/// all still lives in code (GroceryStore.Persistence.Identity.Permissions). Used directly by
/// RolePermissionsController's admin screen, and indirectly (via IRolePermissionCache) by
/// PermissionAuthorizationHandler on every authorization check.
/// </summary>
public interface IRolePermissionService
{
    /// <summary>All current grants, grouped by role name.</summary>
    Task<IReadOnlyDictionary<string, string[]>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Replaces the full set of permissions granted to a role with exactly the given set.</summary>
    Task SetRolePermissionsAsync(string roleName, IReadOnlyCollection<string> permissions, CancellationToken ct = default);
}
