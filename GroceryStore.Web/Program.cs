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
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Serilog;
using System.Globalization;
using System.Security.Cryptography.X509Certificates;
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

// ---- Settings saved from the Settings screen (Store/Backup/Email/Printer/Loyalty/WhatsApp)
// are written by AppSettingsService to store-settings.json in this same per-user folder — NOT
// into appsettings.json. Layer that file on top of the built-in configuration (optional, since
// it won't exist until the first save) so IOptions<T>/IOptionsMonitor<T>/IOptionsSnapshot<T>
// consumers actually see values saved from the UI instead of only ever seeing appsettings.json's
// shipped defaults. reloadOnChange lets IOptionsMonitor<T> react immediately after a save;
// IOptionsSnapshot<T> consumers pick it up on their next request/scope. ----
var storeSettingsPath = Path.Combine(appDataDirectory, "store-settings.json");
builder.Configuration.AddJsonFile(storeSettingsPath, optional: true, reloadOnChange: true);

// ---- Electron.NET: run this ASP.NET Core app inside a native desktop window ----
// When launched normally with `dotnet run`/IIS it behaves exactly like a web app;
// when launched via `electronize start`/the packaged .exe, HybridSupport.IsElectronActive
// becomes true and a native window opens automatically pointing at this same app.
builder.Services.AddElectron();
builder.WebHost.UseElectron(args);

// ---- Allow other devices on the same local network (cashier terminals, manager's
// laptop/phone, etc.) to reach THIS SAME running instance over the LAN via a plain web
// browser, instead of each device needing its own separate install/database.
//
// UseElectron (above) already bound Kestrel to a port, but only on the loopback address
// (127.0.0.1/localhost) - reachable from this machine only. Re-binding to 0.0.0.0 on that
// same port makes Kestrel accept connections from any network interface, while the
// Electron desktop window on THIS machine keeps working exactly as before, since it loads
// "http://localhost:<port>" and 0.0.0.0 still answers on localhost too.
//
// This machine becomes the "server": it keeps running the app + the SQLite database.
// Other devices don't install anything - they just open a browser and go to
// http://<this-machine's-LAN-IP>:<port> (e.g. http://192.168.1.5:8000). Find the LAN IP
// via `ipconfig` (Windows) on this machine, and make sure Windows Firewall allows inbound
// connections on that port for other devices to reach it.
if (HybridSupport.IsElectronActive)
{
    if (!int.TryParse(BridgeSettings.WebPort, out var electronPort))
    {
        electronPort = 8000;
    }
    // ---- OPTIONAL: trusted HTTPS for remote access (e.g. via Tailscale) ----
    // Entirely optional and non-breaking: if no certificate is found here, this does
    // nothing and the app keeps working exactly as before over plain HTTP. To enable it
    // (after turning on "HTTPS Certificates" for your tailnet in the Tailscale admin
    // console):
    //   1) On this machine, run: tailscale cert <this-machine>.<your-tailnet>.ts.net
    //   2) Rename the two files it creates to "tailscale.crt" and "tailscale.key"
    //   3) Copy both into: %LOCALAPPDATA%\GroceryStorePOS\certs\
    //   4) Restart Rawaj - it will then ALSO listen on https://<tailscale-address>:8443
    //      with a real, browser-trusted certificate (no security warnings), which is also
    //      what lets browsers offer the full "Install app" prompt for the PWA.
    var certDirectory = Path.Combine(appDataDirectory, "certs");
    var certPath = Path.Combine(certDirectory, "tailscale.crt");
    var keyPath = Path.Combine(certDirectory, "tailscale.key");
    const int remoteHttpsPort = 8443;

    X509Certificate2? tailscaleCertificate = null;
    if (File.Exists(certPath) && File.Exists(keyPath))
    {
        try
        {
            var pemCertificate = X509Certificate2.CreateFromPemFile(certPath, keyPath);

            tailscaleCertificate = X509CertificateLoader.LoadPkcs12(
                pemCertificate.Export(X509ContentType.Pkcs12), password: null);

            Console.WriteLine(
                $"[Tailscale HTTPS] Loaded: {tailscaleCertificate.Subject}");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[Tailscale HTTPS] Could not load certificate: {ex.Message}");
        }
    }

    // NOTE: once any endpoint is configured explicitly here, UseUrls/ASPNETCORE_URLS would be
    // ignored for this host - so both the plain-HTTP and (optional) HTTPS endpoints are always
    // both declared together in this one place.
    builder.WebHost.ConfigureKestrel(options =>
    {
        options.ListenAnyIP(electronPort);

        if (tailscaleCertificate is not null)
        {
            options.ListenAnyIP(remoteHttpsPort, listenOptions => listenOptions.UseHttps(tailscaleCertificate));
        }
    });
}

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
builder.Services.AddSignalR();

// Powers the "Settings > Network" tab (LAN IP list + scan-to-connect QR codes).
builder.Services.AddSingleton<GroceryStore.Web.Services.INetworkAccessInfoProvider, GroceryStore.Web.Services.NetworkAccessInfoProvider>();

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
    await GroceryStoreCatalogSeeder.SeedAsync(scope.ServiceProvider);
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

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = new FileExtensionContentTypeProvider
    {
        Mappings = { [".webmanifest"] = "application/manifest+json" }
    }
});

// Product images (and any other uploaded files) are saved under appDataDirectory (a writable
// per-user folder), not under wwwroot — see the comment in DependencyInjection.AddInfrastructure.
// Serve that folder at the same "/uploads/..." URL the app already generates and stores in the
// database (Product.ImagePath etc.), so nothing else in the code needs to change.
var uploadsPhysicalPath = Path.Combine(appDataDirectory, "uploads");
Directory.CreateDirectory(uploadsPhysicalPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPhysicalPath),
    RequestPath = "/uploads"
});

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

app.MapHub<GroceryStore.Web.Hubs.CustomerDisplayHub>("/hubs/customer-display");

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
        Icon = Path.Combine(AppContext.BaseDirectory, "wwwroot", "icon.ico"),
        // ---- Without this, Electron's renderer exposes Node's `require`/`process`/`module`
        // globals. The UMD build of signalr.min.js detects that and assumes it's running in
        // Node, so it tries to `require('ws')` for the WebSocket transport - which isn't
        // bundled, so it throws "Trying to import 'ws' in the browser" as soon as
        // HubConnectionBuilder().build() runs. That's a synchronous, uncaught exception in the
        // middle of the page's <script> block, so every line after it (including the call that
        // loads the POS product grid) never executes. A plain browser tab has no `require`, so
        // signalR takes the normal browser WebSocket path there and everything works - which is
        // why the bug only shows up in the packaged Electron app. Disabling NodeIntegration (and
        // enabling ContextIsolation, its recommended/secure pairing) removes those Node globals
        // from the page so it behaves like a real browser. ----
        WebPreferences = new WebPreferences
        {
            NodeIntegration = false,
            ContextIsolation = true
        }
    };

    if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        options.AutoHideMenuBar = true;

    var window = await Electron.WindowManager.CreateWindowAsync(options);

    window.OnReadyToShow += () => window.Show();
    window.OnClosed += () => Electron.App.Quit();
}