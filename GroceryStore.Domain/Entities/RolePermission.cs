using GroceryStore.Domain.Common;

namespace GroceryStore.Domain.Entities;

/// <summary>
/// A single "this role has this permission" grant. The full static list of permission *keys* still
/// lives in code (GroceryStore.Persistence.Identity.Permissions) — that catalog doesn't change without
/// a code change and a new screen to act on it. What's DB-backed now is *which roles have which of
/// those permissions*, editable from the "الأدوار والصلاحيات" admin screen (RolePermissionsController)
/// without a redeploy. See PermissionAuthorizationHandler / IRolePermissionCache for how this is read
/// at request time, and GroceryStoreDbContextSeeder for the first-run defaults.
/// </summary>
public class RolePermission : BaseEntity
{
    public string RoleName { get; set; } = default!;
    public string Permission { get; set; } = default!;
}
