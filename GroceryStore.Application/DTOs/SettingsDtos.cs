namespace GroceryStore.Application.DTOs;

/// <summary>
/// General, store-wide settings edited from the Settings screen. Persisted to appsettings.json
/// (see GroceryStore.Infrastructure.Settings.AppSettingsService) rather than the database, since
/// it's small, single-row, environment-ish configuration rather than transactional business data.
/// </summary>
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
    bool LoyaltyEnabled = false,
    decimal LoyaltyPointsPerCurrencyUnit = 0.1m,
    decimal LoyaltyCurrencyPerPoint = 1m,
    decimal LoyaltyMinimumPointsToRedeem = 10m,
    int LoyaltyPointsExpiryDays = 0);

public record BackupFileDto(string FileName, string FullPath, long SizeBytes, DateTime CreatedAtUtc);
