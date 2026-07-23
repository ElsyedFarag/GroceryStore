using GroceryStore.Persistence.Identity;

namespace GroceryStore.Web.Authorization;

/// <summary>
/// The fixed catalog of permission *keys* the app knows about — this still lives in code because
/// registering an ASP.NET Core authorization policy (Program.cs) has to happen at startup before
/// anything could plausibly read the database, and because adding a genuinely new permission is a
/// code change (some controller/view has to start checking it) regardless of how grants are stored.
///
/// What role has which of these permissions is no longer decided here — it's DB-backed, editable
/// from the "الأدوار والصلاحيات" screen (RolePermissionsController), and read at request time
/// through IRolePermissionCache. GroceryStoreDbContextSeeder seeds sensible first-run defaults.
/// </summary>
public static class RolePermissions
{
    public static IEnumerable<string> AllPermissions => new[]
    {
        Permissions.ProductsManagement, Permissions.CategoriesManagement, Permissions.SuppliersManagement,
        Permissions.PurchasesManagement, Permissions.SalesManagement, Permissions.InventoryManagement,
        Permissions.Reports, Permissions.UsersManagement, Permissions.SettingsManagement,
        Permissions.EditProductPrice, Permissions.CancelPurchaseInvoice
    };

    /// <summary>Arabic display label for each permission, used by the role/permission matrix screen.</summary>
    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        [Permissions.ProductsManagement] = "إدارة المنتجات",
        [Permissions.CategoriesManagement] = "إدارة الفئات",
        [Permissions.SuppliersManagement] = "إدارة الموردين",
        [Permissions.PurchasesManagement] = "إدارة فواتير الشراء",
        [Permissions.SalesManagement] = "إدارة المبيعات ونقطة البيع",
        [Permissions.InventoryManagement] = "إدارة المخزون",
        [Permissions.Reports] = "التقارير",
        [Permissions.UsersManagement] = "إدارة المستخدمين",
        [Permissions.SettingsManagement] = "إعدادات النظام",
        [Permissions.EditProductPrice] = "تعديل سعر المنتج (صلاحية دقيقة)",
        [Permissions.CancelPurchaseInvoice] = "إلغاء فاتورة شراء (صلاحية دقيقة)",
    };
}
