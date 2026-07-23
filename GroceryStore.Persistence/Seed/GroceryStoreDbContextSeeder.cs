using GroceryStore.Domain.Entities;
using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Persistence.Seed;

/// <summary>
/// Call GroceryStoreDbContextSeeder.SeedAsync(app.Services) once at startup (in Program.cs)
/// after applying migrations, to guarantee the three roles, one Admin account, and the default
/// role→permission grants always exist.
/// </summary>
public static class GroceryStoreDbContextSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        const string adminEmail = "admin@grocerystore.local";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);

        if (adminUser is null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "System Administrator",
                EmailConfirmed = true,
                IsActive = true,
                // The seeded password is public (it's in the README), so the account is
                // useless as a credential until the operator picks their own — enforced by
                // ForcePasswordChangeMiddleware, which redirects every request to
                // /Account/ChangePasswordRequired until this flag is cleared.
                MustChangePassword = true
            };

            // NOTE: this is a known default password; MustChangePassword above is what
            // actually keeps the account safe, not secrecy of this value.
            var result = await userManager.CreateAsync(adminUser, "Admin@12345");

            if (result.Succeeded)
                await userManager.AddToRoleAsync(adminUser, Roles.Admin);
        }

        await SeedDefaultRolePermissionsAsync(scope.ServiceProvider);
    }

    /// <summary>
    /// Only runs when the RolePermissions table is completely empty (fresh install, or an
    /// upgrade from a version that still used the old hardcoded RolePermissions.Map). Once an
    /// admin has saved anything from the "الأدوار والصلاحيات" screen, this never touches the
    /// table again — it does not "top up" or reconcile, so admin edits are never silently
    /// overwritten on a later app restart.
    /// </summary>
    private static async Task SeedDefaultRolePermissionsAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GroceryStoreDbContext>();
        if (await db.RolePermissionEntries.AnyAsync()) return;

        // These are the same defaults the app shipped with before the DB-backed permissions
        // screen existed: pricing and cancelling a purchase invoice are Admin-only; everything
        // else follows each role's obvious area of responsibility.
        var defaults = new (string Role, string[] Permissions)[]
        {
            (Roles.Admin, new[]
            {
                Permissions.ProductsManagement, Permissions.CategoriesManagement, Permissions.SuppliersManagement,
                Permissions.PurchasesManagement, Permissions.SalesManagement, Permissions.InventoryManagement,
                Permissions.Reports, Permissions.UsersManagement, Permissions.SettingsManagement,
                Permissions.EditProductPrice, Permissions.CancelPurchaseInvoice
            }),
            (Roles.Cashier, new[]
            {
                Permissions.SalesManagement, Permissions.Reports
            }),
            (Roles.StoreKeeper, new[]
            {
                Permissions.ProductsManagement, Permissions.CategoriesManagement, Permissions.SuppliersManagement,
                Permissions.PurchasesManagement, Permissions.InventoryManagement, Permissions.Reports
            })
        };

        foreach (var (role, permissions) in defaults)
        {
            foreach (var permission in permissions)
            {
                db.RolePermissionEntries.Add(new RolePermission { RoleName = role, Permission = permission });
            }
        }

        await db.SaveChangesAsync();
    }
}
