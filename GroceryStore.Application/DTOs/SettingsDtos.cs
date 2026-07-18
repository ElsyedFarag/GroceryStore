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
    int BackupRetentionCount);

public record BackupFileDto(string FileName, string FullPath, long SizeBytes, DateTime CreatedAtUtc);
