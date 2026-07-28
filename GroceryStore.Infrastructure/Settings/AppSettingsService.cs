using System.Text.Json;
using System.Text.Json.Nodes;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.Settings;

/// <summary>
/// Persists store settings into store-settings.json under the app's per-user data folder,
/// rather than a database table — this is small, single-row, environment-style configuration.
/// Program.cs layers this file on top of appsettings.json as an additional (optional,
/// reloadOnChange: true) configuration source, so IOptionsMonitor&lt;T&gt;/IOptionsSnapshot&lt;T&gt;
/// consumers (the auto-backup job, loyalty/email/WhatsApp services, etc.) pick up changes here
/// without needing a restart.
///
/// Uses System.Text.Json.Nodes so only the relevant section's keys are touched each time —
/// everything else in the file is preserved untouched.
/// </summary>
public class AppSettingsService : IAppSettingsService
{
    private readonly string _appSettingsPath;
    private readonly ILogger<AppSettingsService> _logger;
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    public AppSettingsService(string appDataDirectory, ILogger<AppSettingsService> logger)
    {
        _appSettingsPath = Path.Combine(appDataDirectory, "store-settings.json");
        _logger = logger;
    }

    public async Task<StoreSettingsDto> GetAsync(CancellationToken ct = default)
    {
        var root = await ReadRootAsync(ct);

        var store = root["Store"]?.AsObject();
        var backup = root["Backup"]?.AsObject();
        var email = root["Email"]?.AsObject();
        var printer = root["Printer"]?.AsObject();
        var loyalty = root["Loyalty"]?.AsObject();
        var whatsApp = root["WhatsApp"]?.AsObject();
        var ai = root["Ai"]?.AsObject();

        var emailAdminRecipients = email?["AdminRecipients"]?.AsArray()
            ?.Select(r => r?.GetValue<string>() ?? "")
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .ToList() ?? new();

        return new StoreSettingsDto(
            StoreName: store?["Name"]?.GetValue<string>() ?? "نظام إدارة محل البقالة",
            StoreAddress: store?["Address"]?.GetValue<string>(),
            StorePhone: store?["Phone"]?.GetValue<string>(),
            StoreEmail: store?["Email"]?.GetValue<string>(),
            TaxNumber: store?["TaxNumber"]?.GetValue<string>(),
            LogoPath: store?["LogoPath"]?.GetValue<string>(),
            InvoiceFooterNote: store?["InvoiceFooterNote"]?.GetValue<string>(),
            AutoBackupEnabled: backup?["AutoBackupEnabled"]?.GetValue<bool>() ?? false,
            AutoBackupIntervalHours: backup?["AutoBackupIntervalHours"]?.GetValue<int>() ?? 24,
            BackupRetentionCount: backup?["RetentionCount"]?.GetValue<int>() ?? 14,
            EmailEnabled: email?["Enabled"]?.GetValue<bool>() ?? false,
            EmailSmtpHost: email?["SmtpHost"]?.GetValue<string>() ?? "",
            EmailSmtpPort: email?["SmtpPort"]?.GetValue<int>() ?? 587,
            EmailSmtpUsername: email?["SmtpUsername"]?.GetValue<string>(),
            EmailSmtpPassword: email?["SmtpPassword"]?.GetValue<string>(),
            EmailEnableSsl: email?["EnableSsl"]?.GetValue<bool>() ?? true,
            EmailFromAddress: email?["FromAddress"]?.GetValue<string>() ?? "",
            EmailFromName: email?["FromName"]?.GetValue<string>() ?? "نظام إدارة البقالة",
            EmailAdminRecipients: emailAdminRecipients,
            ThermalPrinterEnabled: printer?["ThermalPrinterEnabled"]?.GetValue<bool>() ?? false,
            ThermalPrinterName: printer?["ThermalPrinterName"]?.GetValue<string>() ?? "",
            PrinterPageWidthMm: printer?["PageWidthMm"]?.GetValue<int>() ?? 80,
            PrinterLeftMarginMm: printer?["LeftMarginMm"]?.GetValue<int>() ?? 2,
            PrinterRightMarginMm: printer?["RightMarginMm"]?.GetValue<int>() ?? 2,
            PrinterAutoPrint: printer?["AutoPrintReceipt"]?.GetValue<bool>() ?? false,
            PrinterConnectionType: printer?["ConnectionType"]?.GetValue<string>() ?? "Windows",
            PrinterIpAddress: printer?["IpAddress"]?.GetValue<string>(),
            PrinterPort: printer?["Port"]?.GetValue<int>() ?? 9100,
            PrinterCutPaper: printer?["CutPaper"]?.GetValue<bool>() ?? true,
            PrinterOpenCashDrawer: printer?["OpenCashDrawer"]?.GetValue<bool>() ?? false,
            LoyaltyEnabled: loyalty?["Enabled"]?.GetValue<bool>() ?? false,
            LoyaltyPointsPerCurrencyUnit: loyalty?["PointsPerCurrencyUnit"]?.GetValue<decimal>() ?? 0.1m,
            LoyaltyCurrencyPerPoint: loyalty?["CurrencyPerPoint"]?.GetValue<decimal>() ?? 1m,
            LoyaltyMinimumPointsToRedeem: loyalty?["MinimumPointsToRedeem"]?.GetValue<decimal>() ?? 10m,
            LoyaltyPointsExpiryDays: loyalty?["PointsExpiryDays"]?.GetValue<int>() ?? 0,
            WhatsAppEnabled: whatsApp?["Enabled"]?.GetValue<bool>() ?? false,
            WhatsAppPhoneNumberId: whatsApp?["PhoneNumberId"]?.GetValue<string>() ?? "",
            WhatsAppAccessToken: whatsApp?["AccessToken"]?.GetValue<string>() ?? "",
            WhatsAppBusinessAccountId: whatsApp?["BusinessAccountId"]?.GetValue<string>(),
            WhatsAppApiVersion: whatsApp?["ApiVersion"]?.GetValue<string>() ?? "v20.0",
            WhatsAppDefaultCountryCode: whatsApp?["DefaultCountryCode"]?.GetValue<string>(),
            WhatsAppSendOnCheckout: whatsApp?["SendOnCheckout"]?.GetValue<bool>() ?? false,
            VatEnabled: store?["VatEnabled"]?.GetValue<bool>() ?? false,
            VatRate: store?["VatRate"]?.GetValue<decimal>() ?? 14m,
            GoogleDriveBackupEnabled: backup?["GoogleDriveBackupEnabled"]?.GetValue<bool>() ?? false,
            GoogleDriveClientId: backup?["GoogleDriveClientId"]?.GetValue<string>(),
            GoogleDriveClientSecret: backup?["GoogleDriveClientSecret"]?.GetValue<string>(),
            WhatsAppOwnerNotificationNumber: whatsApp?["OwnerNotificationNumber"]?.GetValue<string>(),
            AiAssistantEnabled: ai?["Enabled"]?.GetValue<bool>() ?? false,
            AiProvider: ai?["Provider"]?.GetValue<string>() ?? "OpenAI",
            AiApiKey: ai?["ApiKey"]?.GetValue<string>(),
            AiModel: ai?["Model"]?.GetValue<string>() ?? "gpt-4o-mini",
            AiBaseUrl: ai?["BaseUrl"]?.GetValue<string>(),
            AiMaxOutputTokens: ai?["MaxOutputTokens"]?.GetValue<int>() ?? 700);
    }

    public async Task UpdateAsync(StoreSettingsDto settings, CancellationToken ct = default)
    {
        await WriteLock.WaitAsync(ct);
        try
        {
            var root = await ReadRootAsync(ct);

            var store = root["Store"]?.AsObject() ?? new JsonObject();
            store["Name"] = settings.StoreName;
            store["Address"] = settings.StoreAddress;
            store["Phone"] = settings.StorePhone;
            store["Email"] = settings.StoreEmail;
            store["TaxNumber"] = settings.TaxNumber;
            store["LogoPath"] = settings.LogoPath;
            store["InvoiceFooterNote"] = settings.InvoiceFooterNote;
            store["VatEnabled"] = settings.VatEnabled;
            store["VatRate"] = settings.VatRate;
            root["Store"] = store;

            var backup = root["Backup"]?.AsObject() ?? new JsonObject();
            backup["AutoBackupEnabled"] = settings.AutoBackupEnabled;
            backup["AutoBackupIntervalHours"] = settings.AutoBackupIntervalHours;
            backup["RetentionCount"] = settings.BackupRetentionCount;
            backup["GoogleDriveBackupEnabled"] = settings.GoogleDriveBackupEnabled;
            backup["GoogleDriveClientId"] = settings.GoogleDriveClientId ?? "";
            backup["GoogleDriveClientSecret"] = settings.GoogleDriveClientSecret ?? "";
            root["Backup"] = backup;

            var email = root["Email"]?.AsObject() ?? new JsonObject();
            email["Enabled"] = settings.EmailEnabled;
            email["SmtpHost"] = settings.EmailSmtpHost;
            email["SmtpPort"] = settings.EmailSmtpPort;
            email["SmtpUsername"] = settings.EmailSmtpUsername ?? "";
            email["SmtpPassword"] = settings.EmailSmtpPassword ?? "";
            email["EnableSsl"] = settings.EmailEnableSsl;
            email["FromAddress"] = settings.EmailFromAddress;
            email["FromName"] = settings.EmailFromName;
            var recipients = new JsonArray();
            if (settings.EmailAdminRecipients?.Count > 0)
                foreach (var r in settings.EmailAdminRecipients)
                    recipients.Add(r);
            email["AdminRecipients"] = recipients;
            root["Email"] = email;

            var printer = root["Printer"]?.AsObject() ?? new JsonObject();
            printer["ThermalPrinterEnabled"] = settings.ThermalPrinterEnabled;
            printer["ThermalPrinterName"] = settings.ThermalPrinterName;
            printer["PageWidthMm"] = settings.PrinterPageWidthMm;
            printer["LeftMarginMm"] = settings.PrinterLeftMarginMm;
            printer["RightMarginMm"] = settings.PrinterRightMarginMm;
            printer["AutoPrintReceipt"] = settings.PrinterAutoPrint;
            printer["ConnectionType"] = settings.PrinterConnectionType;
            printer["IpAddress"] = settings.PrinterIpAddress ?? "";
            printer["Port"] = settings.PrinterPort;
            printer["CutPaper"] = settings.PrinterCutPaper;
            printer["OpenCashDrawer"] = settings.PrinterOpenCashDrawer;
            root["Printer"] = printer;

            var loyalty = root["Loyalty"]?.AsObject() ?? new JsonObject();
            loyalty["Enabled"] = settings.LoyaltyEnabled;
            loyalty["PointsPerCurrencyUnit"] = settings.LoyaltyPointsPerCurrencyUnit;
            loyalty["CurrencyPerPoint"] = settings.LoyaltyCurrencyPerPoint;
            loyalty["MinimumPointsToRedeem"] = settings.LoyaltyMinimumPointsToRedeem;
            loyalty["PointsExpiryDays"] = settings.LoyaltyPointsExpiryDays;
            root["Loyalty"] = loyalty;

            var whatsApp = root["WhatsApp"]?.AsObject() ?? new JsonObject();
            whatsApp["Enabled"] = settings.WhatsAppEnabled;
            whatsApp["PhoneNumberId"] = settings.WhatsAppPhoneNumberId;
            whatsApp["AccessToken"] = settings.WhatsAppAccessToken;
            whatsApp["BusinessAccountId"] = settings.WhatsAppBusinessAccountId ?? "";
            whatsApp["ApiVersion"] = string.IsNullOrWhiteSpace(settings.WhatsAppApiVersion) ? "v20.0" : settings.WhatsAppApiVersion;
            whatsApp["DefaultCountryCode"] = settings.WhatsAppDefaultCountryCode ?? "";
            whatsApp["SendOnCheckout"] = settings.WhatsAppSendOnCheckout;
            whatsApp["OwnerNotificationNumber"] = settings.WhatsAppOwnerNotificationNumber ?? "";
            root["WhatsApp"] = whatsApp;

            var ai = root["Ai"]?.AsObject() ?? new JsonObject();
            ai["Enabled"] = settings.AiAssistantEnabled;
            ai["Provider"] = string.IsNullOrWhiteSpace(settings.AiProvider) ? "OpenAI" : settings.AiProvider;
            ai["ApiKey"] = settings.AiApiKey ?? "";
            ai["Model"] = string.IsNullOrWhiteSpace(settings.AiModel) ? "gpt-4o-mini" : settings.AiModel;
            ai["BaseUrl"] = settings.AiBaseUrl ?? "";
            ai["MaxOutputTokens"] = settings.AiMaxOutputTokens <= 0 ? 700 : settings.AiMaxOutputTokens;
            root["Ai"] = ai;

            var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_appSettingsPath, json, ct);

            _logger.LogInformation("Store settings updated (store name: {StoreName}, thermal printer: {PrinterEnabled}, loyalty: {LoyaltyEnabled}).", settings.StoreName, settings.ThermalPrinterEnabled, settings.LoyaltyEnabled);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private async Task<JsonObject> ReadRootAsync(CancellationToken ct)
    {
        if (!File.Exists(_appSettingsPath))
            return new JsonObject();

        var text = await File.ReadAllTextAsync(_appSettingsPath, ct);
        return JsonNode.Parse(text)?.AsObject() ?? new JsonObject();
    }
}
