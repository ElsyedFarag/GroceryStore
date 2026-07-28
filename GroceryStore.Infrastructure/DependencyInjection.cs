using GroceryStore.Application.Interfaces;
using GroceryStore.Infrastructure.Backup;
using GroceryStore.Infrastructure.BackgroundJobs;
using GroceryStore.Infrastructure.FileStorage;
using GroceryStore.Infrastructure.Licensing;
using GroceryStore.Infrastructure.Notifications;
using GroceryStore.Infrastructure.Printing;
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
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string webRootPath, string appDataDirectory)
    {
        // NOTE: uploaded files (product images, etc.) must NOT be saved under webRootPath.
        // When packaged with Electron.NET, the app is normally installed under Program Files,
        // which is read-only for a normal (non-admin) user — writing there throws
        // UnauthorizedAccessException the moment a product image is added or edited.
        // appDataDirectory (%LocalAppData%\GroceryStorePOS, same folder used for the SQLite db)
        // is always writable per-user, so uploads go there instead.
        services.AddSingleton<IFileStorageService>(sp =>
            new LocalFileStorageService(appDataDirectory, sp.GetRequiredService<ILogger<LocalFileStorageService>>()));

        services.AddScoped<IDatabaseBackupService, SqliteBackupService>();
        services.AddScoped<ICloudBackupService>(sp =>
            new GoogleDriveBackupService(
                sp.GetRequiredService<IAppSettingsService>(),
                appDataDirectory,
                sp.GetRequiredService<ILogger<GoogleDriveBackupService>>()));
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddScoped<IInvoicePdfService, InvoicePdfService>();
        services.AddScoped<IAppSettingsService>(sp =>
            new AppSettingsService(appDataDirectory, sp.GetRequiredService<ILogger<AppSettingsService>>())); services.AddScoped<IEmailService, SmtpEmailService>();
        services.AddScoped<IThermalPrinterService>(sp =>
            new ThermalPrinterService(
                sp.GetRequiredService<IAppSettingsService>(),
                webRootPath,
                sp.GetRequiredService<ILogger<ThermalPrinterService>>()));

        // "Store" / "Backup" / "Email" / "Printer" / "Loyalty" sections of appsettings.json — edited live from the Settings screen
        // (see AppSettingsService), picked up automatically here thanks to the host's default
        // reloadOnChange:true file watcher on appsettings.json.
        services.AddOptions<StoreOptions>().BindConfiguration("Store");
        services.AddOptions<BackupOptions>().BindConfiguration("Backup");
        services.AddOptions<EmailOptions>().BindConfiguration("Email");
        services.AddOptions<PrinterOptions>().BindConfiguration("Printer");
        services.AddOptions<LoyaltyOptions>().BindConfiguration("Loyalty");

        // "WhatsApp" section of appsettings.json — edited live from the Settings screen
        // (تكامل واتساب tab). Sends invoices through Meta's official WhatsApp Cloud API.
        services.AddOptions<WhatsAppOptions>().BindConfiguration("WhatsApp");
        services.AddHttpClient(nameof(WhatsAppCloudApiService), client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddScoped<IWhatsAppService, WhatsAppCloudApiService>();

        // "Ai" section of appsettings.json — edited live from the Settings screen (المساعد الذكي tab).
        // Connects the Inventory Assistant's chat to an external AI/LLM provider (OpenAI, Anthropic,
        // or any OpenAI-compatible endpoint); disabled by default, in which case (and on any call
        // failure) InventoryAssistantService falls back to its built-in offline rule-based answers.
        services.AddOptions<AiOptions>().BindConfiguration("Ai");
        services.AddHttpClient(nameof(GroceryStore.Infrastructure.Ai.AiChatClient), client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddScoped<IAiChatClient, GroceryStore.Infrastructure.Ai.AiChatClient>();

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

        // Retries WhatsApp invoice sends that failed at checkout (typically: no internet at the
        // time of sale) on a backoff schedule — see OutboxService for the enqueue/backoff policy.
        services.AddHostedService<OutboxDispatcherJob>();

        // ---- Licensing / activation (see GroceryStore.LicenseServer) ----
        services.AddOptions<LicenseOptions>().BindConfiguration("Licensing");
        services.AddHttpClient(nameof(LicenseService), client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<ILicenseService, LicenseService>();
        services.AddSingleton<IEulaAcceptanceService, EulaAcceptanceService>();
        services.AddHostedService<LicenseRefreshJob>();

        // Owner → customer one-way messages, delivered through the same license server.
        services.AddHttpClient(nameof(LicenseServerAnnouncementFetcher), client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddScoped<IOwnerAnnouncementFetcher, LicenseServerAnnouncementFetcher>();
        services.AddHostedService<OwnerAnnouncementPollingJob>();

        return services;
    }
}
