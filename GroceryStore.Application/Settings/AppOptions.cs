namespace GroceryStore.Application.Settings;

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

/// <summary>
/// Bound from the "Email" section of appsettings.json. Used to send admin alert emails
/// (currently: low-stock digests). Disabled by default — set Enabled to true and fill in
/// SmtpHost + at least one AdminRecipient to turn it on.
/// </summary>
public class EmailOptions
{
    public bool Enabled { get; set; } = false;
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUsername { get; set; }
    public string? SmtpPassword { get; set; }
    public bool EnableSsl { get; set; } = true;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "نظام إدارة البقالة";
    public List<string> AdminRecipients { get; set; } = new();
}

/// <summary>
/// Bound from the "Printer" section of appsettings.json. Configures the thermal printer
/// for receipt printing at the POS. Currently Windows-only (using RawPrinter / GDI).
/// </summary>
public class PrinterOptions
{
    public bool ThermalPrinterEnabled { get; set; } = false;
    public string ThermalPrinterName { get; set; } = string.Empty; // e.g. "Xprinter-80-001"
    public int PageWidthMm { get; set; } = 80;
    public int LeftMarginMm { get; set; } = 2;
    public int RightMarginMm { get; set; } = 2;
    public bool AutoPrintReceipt { get; set; } = false; // if true, print immediately after checkout
}

/// <summary>
/// Bound from the "Loyalty" section of appsettings.json. Configures the loyalty points program.
/// </summary>
public class LoyaltyOptions
{
    public bool Enabled { get; set; } = false;
    /// <summary>How many points earned per currency unit spent (e.g., 0.1 = 1 point per 10 EGP).</summary>
    public decimal PointsPerCurrencyUnit { get; set; } = 0.1m;
    /// <summary>How many currency units a single point is worth when redeemed (e.g., 1 point = 1 EGP).</summary>
    public decimal CurrencyPerPoint { get; set; } = 1m;
    /// <summary>Minimum points balance required to redeem; 0 = no minimum.</summary>
    public decimal MinimumPointsToRedeem { get; set; } = 10m;
    /// <summary>Days until points expire; 0 = never expire.</summary>
    public int PointsExpiryDays { get; set; } = 0;
}
