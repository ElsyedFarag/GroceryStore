using GroceryStore.Domain.Interfaces;
using GroceryStore.Persistence.Identity;
using GroceryStore.Persistence.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        // Lets GroceryStoreDbContext see the current user/IP when it writes AuditLog rows.
        services.AddHttpContextAccessor();

        services.AddDbContext<GroceryStoreDbContext>(options =>
            options.UseSqlite(connectionString, sqlite =>
                sqlite.MigrationsAssembly(typeof(GroceryStoreDbContext).Assembly.FullName)));

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            // Reasonable defaults for a POS/back-office system; tighten as needed.
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = false;

            // Account lockout: after 5 failed attempts, lock the account for 15 minutes.
            // AllowedForNewUsers=true means lockout is enabled by default for every account
            // (including ones created later via Account/Register), not just ones that opt in.
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.AllowedForNewUsers = true;

            options.User.RequireUniqueEmail = false; // cashiers may not have email addresses
        })
            .AddEntityFrameworkStores<GroceryStoreDbContext>()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<ArabicIdentityErrorDescriber>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
