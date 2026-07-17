using GroceryStore.Application;
using GroceryStore.Infrastructure;
using GroceryStore.Infrastructure.Logging;
using GroceryStore.Persistence;
using GroceryStore.Persistence.Seed;
using GroceryStore.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// ---- Logging (Serilog replaces the default provider) ----
builder.Host.UseSerilog((context, loggerConfig) =>
    SerilogConfiguration.Configure(loggerConfig, context.Configuration));

// ---- Layer registrations ----
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Environment.WebRootPath);

// ---- MVC ----
builder.Services.AddControllersWithViews();

// The POS screen posts checkout as JSON via fetch(), not a form post, so the antiforgery
// token travels as a request header instead of a hidden form field.
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");

// ---- Identity cookie behavior (AddPersistence already called AddIdentity) ----
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// ---- Permission-based authorization policies (one per Permissions.* constant) ----
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in RolePermissions.AllPermissions)
    {
        options.AddPolicy(permission, policy =>
            policy.Requirements.Add(new PermissionRequirement(permission)));
    }
});

// ---- Arabic RTL localization support ----
var supportedCultures = new[] { new CultureInfo("ar"), new CultureInfo("en") };
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("ar");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

var app = builder.Build();

// ---- Migrate + seed roles/admin user at startup ----
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<GroceryStoreDbContext>();
    await db.Database.MigrateAsync();
    await GroceryStoreDbContextSeeder.SeedAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRequestLocalization();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
