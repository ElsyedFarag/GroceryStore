namespace GroceryStore.Infrastructure.Settings;

/// <summary>Bound from the "Store" section of appsettings.json.</summary>
public class StoreOptions
{
    public string Name { get; set; } = "نظام إدارة محل البقالة";
    public string? Address { get; set; }
    public string? Phone { get; set; }
}

/// <summary>Bound from the "Backup" section of appsettings.json.</summary>
public class BackupOptions
{
    public string Directory { get; set; } = "C:\\GroceryStoreBackups";
    public bool AutoBackupEnabled { get; set; } = false;
    public int AutoBackupIntervalHours { get; set; } = 24;
    public int RetentionCount { get; set; } = 14;
}
