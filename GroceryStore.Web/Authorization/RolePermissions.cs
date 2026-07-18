using GroceryStore.Persistence.Identity;

namespace GroceryStore.Web.Authorization;

/// <summary>
/// Maps each role to the set of permissions it's granted. Kept as a simple static table rather than
/// a DB-editable permission system since the spec defines a fixed set of roles/permissions; if you
/// need per-user overrides later, this is the seam to replace with a DB-backed lookup.
/// </summary>
public static class RolePermissions
{
    private static readonly Dictionary<string, string[]> Map = new()
    {
        [Roles.Admin] = new[]
        {
            Permissions.ProductsManagement, Permissions.CategoriesManagement, Permissions.SuppliersManagement,
            Permissions.PurchasesManagement, Permissions.SalesManagement, Permissions.InventoryManagement,
            Permissions.Reports, Permissions.UsersManagement, Permissions.SettingsManagement
        },
        [Roles.Cashier] = new[]
        {
            Permissions.SalesManagement, Permissions.Reports
        },
        [Roles.StoreKeeper] = new[]
        {
            Permissions.ProductsManagement, Permissions.CategoriesManagement, Permissions.SuppliersManagement,
            Permissions.PurchasesManagement, Permissions.InventoryManagement, Permissions.Reports
        }
    };

    public static bool RoleHasPermission(string role, string permission)
        => Map.TryGetValue(role, out var permissions) && permissions.Contains(permission);

    public static IEnumerable<string> AllPermissions => new[]
    {
        Permissions.ProductsManagement, Permissions.CategoriesManagement, Permissions.SuppliersManagement,
        Permissions.PurchasesManagement, Permissions.SalesManagement, Permissions.InventoryManagement,
        Permissions.Reports, Permissions.UsersManagement, Permissions.SettingsManagement
    };
}
