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
    /// <summary>"Windows" (spool to an installed/shared Windows printer by name) or "Network" (raw TCP to the printer's own IP).</summary>
    public string ConnectionType { get; set; } = "Windows";
    public string? IpAddress { get; set; }
    public int Port { get; set; } = 9100;
    public bool CutPaper { get; set; } = true;
    public bool OpenCashDrawer { get; set; } = false;
}

/// <summary>
/// Bound from the "WhatsApp" section of appsettings.json. Configures sending sales invoices to
/// customers over Meta's official WhatsApp Cloud API (Graph API). Disabled by default — set
/// Enabled to true and fill in PhoneNumberId + AccessToken (from a Meta Business app) to turn it on.
/// </summary>
public class WhatsAppOptions
{
    public bool Enabled { get; set; } = false;

    /// <summary>The "Phone number ID" of the WhatsApp Business sender number (from Meta's App Dashboard → WhatsApp → API Setup).</summary>
    public string PhoneNumberId { get; set; } = string.Empty;

    /// <summary>A permanent or long-lived access token for the WhatsApp Business app (Graph API "Bearer" token).</summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>Optional — the WhatsApp Business Account ID, kept for reference/diagnostics; not required to send messages.</summary>
    public string? BusinessAccountId { get; set; }

    /// <summary>Graph API version to call, e.g. "v20.0".</summary>
    public string ApiVersion { get; set; } = "v20.0";

    /// <summary>
    /// Country calling code (no '+', e.g. "20" for Egypt) used to convert customer numbers stored
    /// in local format ("01012345678") into the full international format WhatsApp requires.
    /// Numbers already stored in international format are sent as-is.
    /// </summary>
    public string? DefaultCountryCode { get; set; }

    /// <summary>If true, the invoice is sent automatically to the customer's WhatsApp right after checkout (in addition to being available for manual re-send).</summary>
    public bool SendOnCheckout { get; set; } = false;
}

/// <summary>
/// Bound from the "Ai" section of appsettings.json. Configures the optional external AI/LLM
/// connection used by the Inventory Assistant's chat (see IAiChatClient / AiChatClient). Disabled
/// by default — set Enabled to true, pick a Provider and Model, and fill in an ApiKey to turn it on.
/// When disabled (or on any call failure), the assistant falls back to its built-in offline,
/// rule-based answers (see InventoryAssistantService), so the feature always keeps working even
/// without an internet connection or API key.
/// </summary>
public class AiOptions
{
    public bool Enabled { get; set; } = false;

    /// <summary>"OpenAI", "Anthropic", or "Custom" (any OpenAI-Chat-Completions-compatible endpoint,
    /// e.g. a self-hosted Ollama/LM Studio server, or providers like Groq/DeepSeek/OpenRouter).</summary>
    public string Provider { get; set; } = "OpenAI";

    /// <summary>API key / bearer token for the selected provider. Not required for a local Custom
    /// endpoint that doesn't enforce auth (e.g. Ollama), in which case it can be left empty.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Model name to request, e.g. "gpt-4o-mini", "claude-sonnet-4-6", "llama3.1" (for a local server).</summary>
    public string Model { get; set; } = "gpt-4o-mini";

    /// <summary>
    /// Only used when Provider = "Custom": the full base URL of an OpenAI-Chat-Completions-compatible
    /// server, e.g. "http://localhost:11434/v1" for Ollama or "https://api.groq.com/openai/v1" for Groq.
    /// Ignored for "OpenAI" and "Anthropic", which always call their own official endpoints.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>Caps the length of the model's reply so a single question can't run up an unexpectedly large bill.</summary>
    public int MaxOutputTokens { get; set; } = 700;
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
