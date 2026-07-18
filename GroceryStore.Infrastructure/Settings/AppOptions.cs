namespace GroceryStore.Infrastructure.Settings;

/// <summary>Bound from the "Store" section of appsettings.json.</summary>
public class StoreOptions
{
    public string Name { get; set; } = "نظام إدارة محل البقالة";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? TaxNumber { get; set; }
    public string? LogoPath { get; set; }
    public string? InvoiceFooterNote { get; set; }
}

/// <summary>Bound from the "Backup" section of appsettings.json.</summary>
public class BackupOptions
{
    public string Directory { get; set; } = "%LOCALAPPDATA%\\GroceryStorePOS\\Backups";
    public bool AutoBackupEnabled { get; set; } = false;
    public int AutoBackupIntervalHours { get; set; } = 24;
    public int RetentionCount { get; set; } = 14;
}
