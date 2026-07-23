using ElectronNET.API;
using ElectronNET.API.Entities;
using GroceryStore.Application;
using GroceryStore.Infrastructure;
using GroceryStore.Infrastructure.Logging;
using GroceryStore.Persistence;
using GroceryStore.Persistence.Identity;
using GroceryStore.Persistence.Seed;
using GroceryStore.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Globalization;
using System.Threading.RateLimiting;

// Ensure the default thread culture is invariant (decimal separator '.', not ',') before
// anything else runs - this protects background work, EF Core migrations/seeding, and any
// code that executes before the RequestLocalization middleware kicks in on a per-request basis.
//
// Number formatting is based on en-US (so decimal parsing stays '.', not ',' — required for
// EF Core's SQLite decimal collation), but the currency symbol is overridden to the Egyptian
// Pound ("ج.م") instead of en-US's default "$". Without this override, any ToString("C") call
// anywhere in the app would silently display dollar signs on an EGP-priced store.
var egpNumberCulture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
egpNumberCulture.NumberFormat.CurrencySymbol = "ج.م";
egpNumberCulture.NumberFormat.CurrencyPositivePattern = 3; // "1,234.56 ج.م" (symbol after amount, with space)
egpNumberCulture.NumberFormat.CurrencyNegativePattern = 8; // "-1,234.56 ج.م"

CultureInfo.DefaultThreadCurrentCulture = egpNumberCulture;
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("ar");

var builder = WebApplication.CreateBuilder(args);

// ---- SQLite lives in one plain file. If installed under Program Files (read-only for normal
// users), the app folder itself isn't writable — so resolve the .db file to a per-user folder
// that's always writable, instead of trusting the relative path from appsettings.json. ----
var appDataDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "GroceryStorePOS");
Directory.CreateDirectory(appDataDirectory);
var dbPath = Path.Combine(appDataDirectory, "GroceryStoreDb.db");
builder.Configuration["ConnectionStrings:DefaultConnection"] = $"Data Source={dbPath}";

// ---- Electron.NET: run this ASP.NET Core app inside a native desktop window ----
// When launched normally with `dotnet run`/IIS it behaves exactly like a web app;
// when launched via `electronize start`/the packaged .exe, HybridSupport.IsElectronActive
// becomes true and a native window opens automatically pointing at this same app.
builder.Services.AddElectron();
builder.WebHost.UseElectron(args);

// ---- Logging (Serilog replaces the default provider) ----
builder.Host.UseSerilog((context, loggerConfig) =>
    SerilogConfiguration.Configure(loggerConfig, context.Configuration));

// ---- Layer registrations ----
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Environment.WebRootPath, appDataDirectory);
// Overrides the default claims factory AddPersistence's AddIdentity(...) registered, so every
// sign-in cookie also carries a must_change_password claim (see AppUserClaimsPrincipalFactory
// and ForcePasswordChangeMiddleware below). Registered after AddPersistence so this
// implementation wins when the container resolves IUserClaimsPrincipalFactory<ApplicationUser>.
builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, AppUserClaimsPrincipalFactory>();

// ---- MVC ----
builder.Services.AddControllersWithViews();

// ---- Rate limiting: a second line of defense alongside Identity's account lockout.
// Lockout only kicks in per-account after failed *password* attempts; these policies limit
// *request volume* regardless of outcome, which also covers things lockout doesn't (username
// enumeration via rapid-fire login attempts against many different accounts, or a runaway
// client hammering the POS checkout endpoint). ----
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Login/Unlock: keyed by client IP (there's no authenticated user yet at this point),
    // 10 attempts per minute. Generous enough for a genuine typo or two, tight enough to make
    // scripted credential-stuffing against this endpoint impractical.
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(1),
                PermitLimit = 10,
                QueueLimit = 0
            }));

    // POS checkout/print/drawer: keyed by the signed-in cashier, 30 requests per minute — well
    // above any realistic manual checkout pace, but enough to stop a stuck client or a scripted
    // client from hammering the sales-posting endpoint.
    options.AddPolicy("checkout", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.User.Identity?.IsAuthenticated == true
                ? context.User.Identity!.Name ?? "authenticated"
                : context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(1),
                PermitLimit = 30,
                QueueLimit = 0
            }));

    options.OnRejected = async (rejectedContext, ct) =>
    {
        rejectedContext.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        // Login is a normal form post expecting an HTML response; POS endpoints are fetch()
        // calls expecting JSON. Answer each the way its caller can actually handle.
        var acceptsJson = rejectedContext.HttpContext.Request.Headers.Accept
            .Any(h => h?.Contains("application/json") == true);

        if (acceptsJson)
        {
            await rejectedContext.HttpContext.Response.WriteAsJsonAsync(
                new { errors = new[] { "طلبات كثيرة جداً في وقت قصير، حاول مرة أخرى بعد قليل." } },
                cancellationToken: ct);
        }
        else
        {
            await rejectedContext.HttpContext.Response.WriteAsync(
                "طلبات كثيرة جداً في وقت قصير، حاول مرة أخرى بعد قليل.", ct);
        }
    };
});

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

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(12);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});



// ---- Permission-based authorization policies (one per Permissions.* constant) ----
builder.Services.AddSingleton<IRolePermissionCache, RolePermissionCache>();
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
// IMPORTANT: SupportedCultures controls number/date parsing & formatting (CultureInfo.CurrentCulture),
// while SupportedUICultures controls translated strings/resources (CultureInfo.CurrentUICulture).
// These must be kept separate: EF Core's SQLite provider registers a "decimal" collation that calls
// decimal.Parse(string) without specifying CultureInfo.InvariantCulture. Arabic culture ("ar") uses
// ',' as the decimal separator instead of '.', so parsing a stored value like "32.0" under Arabic
// culture throws a FormatException. Keeping the (non-UI) Culture fixed at en-US avoids this while
// still letting the UI display Arabic text and RTL layout via UICulture.
var supportedCultures = new[] { egpNumberCulture };
var supportedUICultures = new[] { new CultureInfo("ar"), new CultureInfo("en") };

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture(culture: egpNumberCulture, uiCulture: new CultureInfo("ar"));
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedUICultures;
});

var app = builder.Build();

// ---- Open the desktop window once Electron (and this ASP.NET host) is ready.
// Only wired up when running through Electron.NET (electronize start / the packaged .exe) -
// a normal `dotnet run`/IIS launch never touches this. ----
if (HybridSupport.IsElectronActive)
{
    Electron.App.Ready += async () => await ElectronAppReadyAsync();
}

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

    // HTTPS/HSTS only make sense for a real web deployment; the Electron desktop shell
    // talks to this app over plain http on the local loopback, so skip them there.
    if (!HybridSupport.IsElectronActive)
    {
        app.UseHsts();
        app.UseHttpsRedirection();
    }
}
else if (!HybridSupport.IsElectronActive)
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRequestLocalization();

// Must run before routing/auth: an unlicensed machine is redirected to /Activation no matter
// what it asked for, so there's no way to reach the rest of the app without activating first.
app.UseMiddleware<GroceryStore.Web.Middleware.LicenseGateMiddleware>();
app.UseSession();

app.UseRouting();

app.UseRateLimiter();

app.UseAuthentication();

// Needs HttpContext.User populated (just above) to read the must_change_password claim, and
// must run before authorization/endpoints so there's no route that slips past it.
app.UseMiddleware<GroceryStore.Web.Middleware.ForcePasswordChangeMiddleware>();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// ---- Opens the desktop window once Electron (and the underlying ASP.NET host) is ready.
// Only invoked when running through Electron.NET (electronize start / the packaged .exe) -
// a normal `dotnet run`/IIS launch never calls this. ----
static async Task ElectronAppReadyAsync()
{
    var options = new BrowserWindowOptions
    {
        Width = 1400,
        Height = 900,
        MinWidth = 1024,
        MinHeight = 640,
        Show = false,
        Title = "Rawaj",
        Icon = Path.Combine(AppContext.BaseDirectory, "wwwroot", "icon.ico")
    };

    if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        options.AutoHideMenuBar = true;

    var window = await Electron.WindowManager.CreateWindowAsync(options);

    window.OnReadyToShow += () => window.Show();
    window.OnClosed += () => Electron.App.Quit();
}