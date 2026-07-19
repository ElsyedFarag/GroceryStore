using GroceryStore.Application.Interfaces;
using GroceryStore.Infrastructure.Backup;
using GroceryStore.Infrastructure.BackgroundJobs;
using GroceryStore.Infrastructure.FileStorage;
using GroceryStore.Infrastructure.Licensing;
using GroceryStore.Infrastructure.Notifications;
using GroceryStore.Infrastructure.Reporting;
using GroceryStore.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using GroceryStore.Application.Settings;

namespace GroceryStore.Infrastructure;

public static class DependencyInjection
{
    /// <param name="webRootPath">Pass builder.Environment.WebRootPath from the Web project's Program.cs
    /// (Infrastructure isn't an ASP.NET Core project itself, so it can't resolve IWebHostEnvironment on its own).</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string webRootPath)
    {
        services.AddSingleton<IFileStorageService>(sp =>
            new LocalFileStorageService(webRootPath, sp.GetRequiredService<ILogger<LocalFileStorageService>>()));

        services.AddScoped<IDatabaseBackupService, SqliteBackupService>();
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddScoped<IAppSettingsService, AppSettingsService>();
        services.AddScoped<IEmailService, SmtpEmailService>();

        // "Store" / "Backup" / "Email" / "Printer" / "Loyalty" sections of appsettings.json — edited live from the Settings screen
        // (see AppSettingsService), picked up automatically here thanks to the host's default
        // reloadOnChange:true file watcher on appsettings.json.
        services.AddOptions<StoreOptions>().BindConfiguration("Store");
        services.AddOptions<BackupOptions>().BindConfiguration("Backup");
        services.AddOptions<EmailOptions>().BindConfiguration("Email");
        services.AddOptions<PrinterOptions>().BindConfiguration("Printer");
        services.AddOptions<LoyaltyOptions>().BindConfiguration("Loyalty");

        // Optional: use a nicer Arabic typeface (e.g. Cairo, matching the web UI) for exported
        // PDFs instead of the "Tahoma" default. Drop the .ttf files under wwwroot/fonts and
        // uncomment below (see wwwroot/fonts/README.md for where to get them):
        //
        // var cairoRegular = Path.Combine(webRootPath, "fonts", "Cairo-Regular.ttf");
        // var cairoBold = Path.Combine(webRootPath, "fonts", "Cairo-Bold.ttf");
        // if (File.Exists(cairoRegular)) QuestPDF.Drawing.FontManager.RegisterFont(File.OpenRead(cairoRegular));
        // if (File.Exists(cairoBold)) QuestPDF.Drawing.FontManager.RegisterFont(File.OpenRead(cairoBold));

        services.AddHostedService<NotificationGenerationJob>();
        services.AddHostedService<AutoBackupJob>();

        // ---- Licensing / activation (see GroceryStore.LicenseServer) ----
        services.AddOptions<LicenseOptions>().BindConfiguration("Licensing");
        services.AddHttpClient(nameof(LicenseService), client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<ILicenseService, LicenseService>();
        services.AddHostedService<LicenseRefreshJob>();

        return services;
    }
}
