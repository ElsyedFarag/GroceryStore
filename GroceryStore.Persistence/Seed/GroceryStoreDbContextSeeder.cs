using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Persistence.Seed;

/// <summary>
/// Call GroceryStoreDbContextSeeder.SeedAsync(app.Services) once at startup (in Program.cs)
/// after applying migrations, to guarantee the three roles and one Admin account always exist.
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
    }
}
