namespace GroceryStore.Application.DTOs;

/// <summary>
/// General, store-wide settings edited from the Settings screen. Persisted to appsettings.json
/// (see GroceryStore.Infrastructure.Settings.AppSettingsService) rather than the database, since
/// it's small, single-row, environment-ish configuration rather than transactional business data.
/// </summary>
/// <summary>
/// A one-way message from you (the app seller) to a customer's install, delivered through
/// GroceryStore.LicenseServer's /api/announcements endpoint and surfaced as a normal in-app
/// notification (see IOwnerAnnouncementFetcher and INotificationService.ImportOwnerAnnouncementsAsync).
/// </summary>
public record OwnerAnnouncementDto(int Id, string Message, DateTime CreatedAtUtc, DateTime? ExpiresAtUtc);

public record StoreSettingsDto(
    string StoreName,
    string? StoreAddress,
    string? StorePhone,
    string? StoreEmail,
    string? TaxNumber,
    string? LogoPath,
    string? InvoiceFooterNote,
    bool AutoBackupEnabled,
    int AutoBackupIntervalHours,
    int BackupRetentionCount,
    bool EmailEnabled = false,
    string EmailSmtpHost = "",
    int EmailSmtpPort = 587,
    string? EmailSmtpUsername = null,
    string? EmailSmtpPassword = null,
    bool EmailEnableSsl = true,
    string EmailFromAddress = "",
    string EmailFromName = "نظام إدارة البقالة",
    List<string>? EmailAdminRecipients = null,
    bool ThermalPrinterEnabled = false,
    string ThermalPrinterName = "",
    int PrinterPageWidthMm = 80,
    int PrinterLeftMarginMm = 2,
    int PrinterRightMarginMm = 2,
    bool PrinterAutoPrint = false,
    // "Windows" = spool raw bytes to a printer installed/shared in Windows (USB or Windows-shared network printer).
    // "Network" = talk directly to the printer's own IP over a raw TCP socket (most LAN/Wi-Fi thermal printers
    // listen on port 9100) — no printer driver installation needed, works from any OS.
    string PrinterConnectionType = "Windows",
    string? PrinterIpAddress = null,
    int PrinterPort = 9100,
    bool PrinterCutPaper = true,
    bool PrinterOpenCashDrawer = false,
    bool LoyaltyEnabled = false,
    decimal LoyaltyPointsPerCurrencyUnit = 0.1m,
    decimal LoyaltyCurrencyPerPoint = 1m,
    decimal LoyaltyMinimumPointsToRedeem = 10m,
    int LoyaltyPointsExpiryDays = 0,
    bool WhatsAppEnabled = false,
    string WhatsAppPhoneNumberId = "",
    string WhatsAppAccessToken = "",
    string? WhatsAppBusinessAccountId = null,
    string WhatsAppApiVersion = "v20.0",
    string? WhatsAppDefaultCountryCode = null,
    bool WhatsAppSendOnCheckout = false);

public record BackupFileDto(string FileName, string FullPath, long SizeBytes, DateTime CreatedAtUtc);
