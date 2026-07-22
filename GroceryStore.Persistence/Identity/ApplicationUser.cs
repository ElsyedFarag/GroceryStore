using Microsoft.AspNetCore.Identity;

namespace GroceryStore.Persistence.Identity;

/// <summary>
/// Application user for ASP.NET Core Identity. Roles used: Admin, Cashier, StoreKeeper.
/// Kept in Persistence (not Domain) because Domain must have zero framework dependencies;
/// Domain entities reference users only by their string Id (e.g. SalesInvoice.CashierId).
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When true, the user is redirected to /Account/ChangePasswordRequired on every request
    /// until they set a new password. Currently only set by the seeder for the default seeded
    /// admin account; the flag and its enforcement (ForcePasswordChangeMiddleware) are generic,
    /// so any future "force this user to rotate their password" admin action can reuse it by
    /// just setting this to true and calling SignInManager.RefreshSignInAsync — no
    /// database column or middleware work needed.
    /// </summary>
    public bool MustChangePassword { get; set; }
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Cashier = "Cashier";
    public const string StoreKeeper = "StoreKeeper";

    public static readonly string[] All = { Admin, Cashier, StoreKeeper };
}

/// <summary>
/// Permission constants used with a claims-based or policy-based authorization scheme
/// (registered as policies in the Web layer's Program.cs).
/// </summary>
public static class Permissions
{
    public const string ProductsManagement = "Permissions.Products";
    public const string CategoriesManagement = "Permissions.Categories";
    public const string SuppliersManagement = "Permissions.Suppliers";
    public const string PurchasesManagement = "Permissions.Purchases";
    public const string SalesManagement = "Permissions.Sales";
    public const string InventoryManagement = "Permissions.Inventory";
    public const string Reports = "Permissions.Reports";
    public const string UsersManagement = "Permissions.Users";
    public const string SettingsManagement = "Permissions.Settings";

    // ---- Finer-grained permissions ----
    // These sit alongside the module-level permissions above rather than replacing them: a user
    // still needs ProductsManagement/PurchasesManagement to reach the relevant screen at all, and
    // additionally needs the specific permission below for the sensitive action within it. Add
    // more of these as new "not everyone who can X should be able to Y" cases come up.

    /// <summary>Required (in addition to ProductsManagement) to change a product's purchase or
    /// selling price when editing it. Without it, the Edit form still works for everything else
    /// (name, category, stock threshold, image...) — only price changes are rejected.</summary>
    public const string EditProductPrice = "Permissions.Products.EditPrice";

    /// <summary>Required (in addition to PurchasesManagement) to cancel an approved/draft purchase
    /// invoice — a destructive action that reverses stock and supplier-balance updates.</summary>
    public const string CancelPurchaseInvoice = "Permissions.Purchases.CancelInvoice";
}
