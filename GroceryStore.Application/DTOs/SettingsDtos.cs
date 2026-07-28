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
    bool WhatsAppSendOnCheckout = false,
    // VAT: selling prices are treated as VAT-inclusive - enabling this doesn't change what the
    // customer pays, it just makes the tax portion show up as its own line on invoices/reports
    // (and is a step toward e-invoice/ETA compliance, which also needs TaxNumber above filled in).
    bool VatEnabled = false,
    decimal VatRate = 14m,
    // Cloud backup: uploads each backup to the store owner's own Google Drive (their own
    // Google Cloud OAuth app - see GoogleDriveBackupService). ClientSecret is stored here the
    // same way SMTP/WhatsApp secrets already are; the actual access/refresh tokens after
    // connecting live separately in google-drive-credentials/ (see GoogleDriveBackupService).
    bool GoogleDriveBackupEnabled = false,
    string? GoogleDriveClientId = null,
    string? GoogleDriveClientSecret = null,
    // The store owner's own WhatsApp number (with country code, e.g. 201012345678) to receive
    // low-stock and near-expiry alerts directly on WhatsApp, in addition to (or instead of) the
    // email digest above. Separate from WhatsAppDefaultCountryCode, which is used for
    // customer-facing messages, not this owner-alert channel.
    string? WhatsAppOwnerNotificationNumber = null,
    // AI Inventory Assistant: optional connection to an external AI/LLM provider so the chat can
    // answer in natural language grounded on the store's real data, instead of (or in addition to)
    // the built-in offline rule-based matching (see IAiChatClient / AiChatClient / AiOptions).
    // When disabled, or if the call fails for any reason, the assistant automatically falls back
    // to its offline answers — the feature never stops working entirely.
    bool AiAssistantEnabled = false,
    // "OpenAI", "Anthropic", or "Custom" (any OpenAI-Chat-Completions-compatible endpoint, e.g. a
    // local Ollama/LM Studio server, or providers like Groq/DeepSeek/OpenRouter).
    string AiProvider = "OpenAI",
    string? AiApiKey = null,
    string AiModel = "gpt-4o-mini",
    // Only used when AiProvider = "Custom": full base URL of the OpenAI-compatible server, e.g.
    // "http://localhost:11434/v1" for Ollama.
    string? AiBaseUrl = null,
    int AiMaxOutputTokens = 700);

public record BackupFileDto(string FileName, string FullPath, long SizeBytes, DateTime CreatedAtUtc);
