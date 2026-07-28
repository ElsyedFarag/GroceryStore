using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Models;
using GroceryStore.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.SettingsManagement)]
public class SettingsController : Controller
{
    private readonly IAppSettingsService _settingsService;
    private readonly IDatabaseBackupService _backupService;
    private readonly IOptionsMonitor<BackupOptions> _backupOptions;
    private readonly IFileStorageService _fileStorage;
    private readonly IThermalPrinterService _thermalPrinterService;
    private readonly INetworkAccessInfoProvider _networkAccessInfoProvider;
    private readonly ICloudBackupService _cloudBackupService;
    private readonly ILicenseService _licenseService;

    public SettingsController(
        IAppSettingsService settingsService,
        IDatabaseBackupService backupService,
        IOptionsMonitor<BackupOptions> backupOptions,
        IFileStorageService fileStorage,
        IThermalPrinterService thermalPrinterService,
        INetworkAccessInfoProvider networkAccessInfoProvider,
        ICloudBackupService cloudBackupService,
        ILicenseService licenseService)
    {
        _settingsService = settingsService;
        _backupService = backupService;
        _backupOptions = backupOptions;
        _fileStorage = fileStorage;
        _thermalPrinterService = thermalPrinterService;
        _networkAccessInfoProvider = networkAccessInfoProvider;
        _cloudBackupService = cloudBackupService;
        _licenseService = licenseService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await BuildViewModelAsync(ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> UpdateGeneral(
        string storeName, string? storeAddress, string? storePhone, string? storeEmail,
        string? taxNumber, string? invoiceFooterNote, IFormFile? logoFile, bool removeLogo,
        bool autoBackupEnabled, int autoBackupIntervalHours, int backupRetentionCount,
        bool vatEnabled, decimal vatRate,
        bool googleDriveBackupEnabled, string? googleDriveClientId, string? googleDriveClientSecret,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(storeName))
        {
            TempData["Error"] = "اسم النظام مطلوب.";
            return RedirectToAction(nameof(Index));
        }

        var current = await _settingsService.GetAsync(ct);
        var logoPath = current.LogoPath;

        // If the secret field is left blank when re-saving (e.g. because the UI only shows a
        // masked placeholder for an already-connected account), keep the existing one instead of
        // wiping it out.
        var resolvedClientSecret = string.IsNullOrWhiteSpace(googleDriveClientSecret)
            ? current.GoogleDriveClientSecret
            : googleDriveClientSecret.Trim();

        if (logoFile is { Length: > 0 })
        {
            try
            {
                await using var stream = logoFile.OpenReadStream();
                var newLogoPath = await _fileStorage.SaveAsync(stream, logoFile.FileName, "store", ct);

                if (!string.IsNullOrWhiteSpace(logoPath))
                    await _fileStorage.DeleteAsync(logoPath, ct);

                logoPath = newLogoPath;
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }
        else if (removeLogo && !string.IsNullOrWhiteSpace(logoPath))
        {
            await _fileStorage.DeleteAsync(logoPath, ct);
            logoPath = null;
        }

        var settings = new StoreSettingsDto(
            storeName.Trim(),
            storeAddress,
            storePhone,
            storeEmail,
            taxNumber,
            logoPath,
            invoiceFooterNote,
            autoBackupEnabled,
            Math.Clamp(autoBackupIntervalHours, 1, 168),
            Math.Clamp(backupRetentionCount, 1, 365),
            // Preserve every other tab's settings — this form only edits the fields above.
            current.EmailEnabled,
            current.EmailSmtpHost,
            current.EmailSmtpPort,
            current.EmailSmtpUsername,
            current.EmailSmtpPassword,
            current.EmailEnableSsl,
            current.EmailFromAddress,
            current.EmailFromName,
            current.EmailAdminRecipients,
            current.ThermalPrinterEnabled,
            current.ThermalPrinterName,
            current.PrinterPageWidthMm,
            current.PrinterLeftMarginMm,
            current.PrinterRightMarginMm,
            current.PrinterAutoPrint,
            current.PrinterConnectionType,
            current.PrinterIpAddress,
            current.PrinterPort,
            current.PrinterCutPaper,
            current.PrinterOpenCashDrawer,
            current.LoyaltyEnabled,
            current.LoyaltyPointsPerCurrencyUnit,
            current.LoyaltyCurrencyPerPoint,
            current.LoyaltyMinimumPointsToRedeem,
            current.LoyaltyPointsExpiryDays,
            // Preserve WhatsApp settings too — this form doesn't edit them either.
            current.WhatsAppEnabled,
            current.WhatsAppPhoneNumberId,
            current.WhatsAppAccessToken,
            current.WhatsAppBusinessAccountId,
            current.WhatsAppApiVersion,
            current.WhatsAppDefaultCountryCode,
            current.WhatsAppSendOnCheckout,
            vatEnabled,
            vatRate <= 0 ? 14m : vatRate,
            googleDriveBackupEnabled,
            string.IsNullOrWhiteSpace(googleDriveClientId) ? null : googleDriveClientId.Trim(),
            resolvedClientSecret,
            current.WhatsAppOwnerNotificationNumber,
            current.AiAssistantEnabled,
            current.AiProvider,
            current.AiApiKey,
            current.AiModel,
            current.AiBaseUrl,
            current.AiMaxOutputTokens);

        await _settingsService.UpdateAsync(settings, ct);
        TempData["Success"] = "تم حفظ الإعدادات بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBackup(CancellationToken ct)
    {
        try
        {
            var result = await _backupService.CreateBackupAsync(ct);
            TempData["Success"] = $"تم إنشاء نسخة احتياطية بنجاح ({Path.GetFileName(result.FilePath)}).";

            var uploadResult = await _cloudBackupService.UploadBackupAsync(result.FilePath, ct);
            if (uploadResult.Succeeded)
            {
                var settings = await _settingsService.GetAsync(ct);
                if (settings.GoogleDriveBackupEnabled)
                    TempData["Success"] += " وتم رفعها إلى Google Drive.";
            }
            else
            {
                TempData["Warning"] = $"تم إنشاء النسخة الاحتياطية محلياً، لكن الرفع إلى Google Drive فشل: {string.Join("؛ ", uploadResult.Errors)}";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"فشل إنشاء النسخة الاحتياطية: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> DownloadBackup(string fileName, CancellationToken ct)
    {
        var details = await _backupService.ListBackupDetailsAsync(ct);
        var file = details.FirstOrDefault(f => f.FileName == fileName);

        if (file is null)
        {
            TempData["Error"] = "ملف النسخة الاحتياطية غير موجود.";
            return RedirectToAction(nameof(Index));
        }

        var bytes = await System.IO.File.ReadAllBytesAsync(file.FullPath, ct);
        return File(bytes, "application/octet-stream", file.FileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateLoyalty(
        bool loyaltyEnabled, decimal loyaltyPointsPerCurrencyUnit, decimal loyaltyCurrencyPerPoint,
        decimal loyaltyMinimumPointsToRedeem, int loyaltyPointsExpiryDays,
        CancellationToken ct)
    {
        var current = await _settingsService.GetAsync(ct);

        var settings = new StoreSettingsDto(
            current.StoreName,
            current.StoreAddress,
            current.StorePhone,
            current.StoreEmail,
            current.TaxNumber,
            current.LogoPath,
            current.InvoiceFooterNote,
            current.AutoBackupEnabled,
            current.AutoBackupIntervalHours,
            current.BackupRetentionCount,
            current.EmailEnabled,
            current.EmailSmtpHost,
            current.EmailSmtpPort,
            current.EmailSmtpUsername,
            current.EmailSmtpPassword,
            current.EmailEnableSsl,
            current.EmailFromAddress,
            current.EmailFromName,
            current.EmailAdminRecipients,
            current.ThermalPrinterEnabled,
            current.ThermalPrinterName,
            current.PrinterPageWidthMm,
            current.PrinterLeftMarginMm,
            current.PrinterRightMarginMm,
            current.PrinterAutoPrint,
            current.PrinterConnectionType,
            current.PrinterIpAddress,
            current.PrinterPort,
            current.PrinterCutPaper,
            current.PrinterOpenCashDrawer,
            loyaltyEnabled,
            Math.Max(loyaltyPointsPerCurrencyUnit, 0),
            Math.Max(loyaltyCurrencyPerPoint, 0.1m),
            Math.Max(loyaltyMinimumPointsToRedeem, 0),
            Math.Max(loyaltyPointsExpiryDays, 0),
            // Preserve WhatsApp + VAT settings — this form doesn't edit them.
            current.WhatsAppEnabled,
            current.WhatsAppPhoneNumberId,
            current.WhatsAppAccessToken,
            current.WhatsAppBusinessAccountId,
            current.WhatsAppApiVersion,
            current.WhatsAppDefaultCountryCode,
            current.WhatsAppSendOnCheckout,
            current.VatEnabled,
            current.VatRate,
            current.GoogleDriveBackupEnabled,
            current.GoogleDriveClientId,
            current.GoogleDriveClientSecret,
            current.WhatsAppOwnerNotificationNumber,
            current.AiAssistantEnabled,
            current.AiProvider,
            current.AiApiKey,
            current.AiModel,
            current.AiBaseUrl,
            current.AiMaxOutputTokens);

        await _settingsService.UpdateAsync(settings, ct);
        TempData["Success"] = "تم حفظ إعدادات برنامج الولاء.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePrinter(
        bool thermalPrinterEnabled, string? thermalPrinterName,
        int printerPageWidthMm, int printerLeftMarginMm, int printerRightMarginMm,
        bool printerAutoPrint, string printerConnectionType, string? printerIpAddress, int printerPort,
        bool printerCutPaper, bool printerOpenCashDrawer,
        CancellationToken ct)
    {
        var current = await _settingsService.GetAsync(ct);

        var connectionType = string.Equals(printerConnectionType, "Network", StringComparison.OrdinalIgnoreCase) ? "Network" : "Windows";

        if (thermalPrinterEnabled)
        {
            if (connectionType == "Windows" && string.IsNullOrWhiteSpace(thermalPrinterName))
            {
                TempData["Error"] = "لتفعيل الطابعة عبر Windows، يجب تحديد اسم الطابعة.";
                return RedirectToAction(nameof(Index));
            }
            if (connectionType == "Network" && string.IsNullOrWhiteSpace(printerIpAddress))
            {
                TempData["Error"] = "لتفعيل الطابعة عبر الشبكة، يجب تحديد عنوان IP الخاص بها.";
                return RedirectToAction(nameof(Index));
            }
        }

        var settings = new StoreSettingsDto(
            current.StoreName,
            current.StoreAddress,
            current.StorePhone,
            current.StoreEmail,
            current.TaxNumber,
            current.LogoPath,
            current.InvoiceFooterNote,
            current.AutoBackupEnabled,
            current.AutoBackupIntervalHours,
            current.BackupRetentionCount,
            current.EmailEnabled,
            current.EmailSmtpHost,
            current.EmailSmtpPort,
            current.EmailSmtpUsername,
            current.EmailSmtpPassword,
            current.EmailEnableSsl,
            current.EmailFromAddress,
            current.EmailFromName,
            current.EmailAdminRecipients,
            thermalPrinterEnabled,
            thermalPrinterName ?? "",
            Math.Clamp(printerPageWidthMm, 50, 120),
            Math.Clamp(printerLeftMarginMm, 0, 10),
            Math.Clamp(printerRightMarginMm, 0, 10),
            printerAutoPrint,
            connectionType,
            printerIpAddress,
            printerPort <= 0 ? 9100 : printerPort,
            printerCutPaper,
            printerOpenCashDrawer,
            // Keep the loyalty settings unchanged — this form doesn't edit them.
            current.LoyaltyEnabled,
            current.LoyaltyPointsPerCurrencyUnit,
            current.LoyaltyCurrencyPerPoint,
            current.LoyaltyMinimumPointsToRedeem,
            current.LoyaltyPointsExpiryDays,
            current.WhatsAppEnabled,
            current.WhatsAppPhoneNumberId,
            current.WhatsAppAccessToken,
            current.WhatsAppBusinessAccountId,
            current.WhatsAppApiVersion,
            current.WhatsAppDefaultCountryCode,
            current.WhatsAppSendOnCheckout,
            current.VatEnabled,
            current.VatRate,
            current.GoogleDriveBackupEnabled,
            current.GoogleDriveClientId,
            current.GoogleDriveClientSecret,
            current.WhatsAppOwnerNotificationNumber,
            current.AiAssistantEnabled,
            current.AiProvider,
            current.AiApiKey,
            current.AiModel,
            current.AiBaseUrl,
            current.AiMaxOutputTokens);

        await _settingsService.UpdateAsync(settings, ct);
        TempData["Success"] = "تم حفظ إعدادات الطابعة الحرارية.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Sends a short test slip to the configured printer so the cashier can confirm the
    /// connection/margins are correct, without needing a real sale.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TestPrint(CancellationToken ct)
    {
        var result = await _thermalPrinterService.TestPrintAsync(ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إرسال الطباعة التجريبية بنجاح."
            : $"فشلت الطباعة التجريبية: {string.Join(" ", result.Errors)}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateEmail(
        bool emailEnabled, string? emailSmtpHost, int emailSmtpPort,
        string? emailSmtpUsername, string? emailSmtpPassword, bool emailEnableSsl,
        string? emailFromAddress, string? emailFromName, string? emailAdminRecipientsStr,
        CancellationToken ct)
    {
        var current = await _settingsService.GetAsync(ct);

        var adminRecipients = string.IsNullOrWhiteSpace(emailAdminRecipientsStr)
            ? new List<string>()
            : emailAdminRecipientsStr.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(r => r.Trim())
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .ToList();

        if (emailEnabled && (string.IsNullOrWhiteSpace(emailSmtpHost) || adminRecipients.Count == 0))
        {
            TempData["Error"] = "لتفعيل البريد الإلكتروني، يجب ملء بيانات SMTP وإضافة متلقيين.";
            return RedirectToAction(nameof(Index));
        }

        var settings = new StoreSettingsDto(
            current.StoreName,
            current.StoreAddress,
            current.StorePhone,
            current.StoreEmail,
            current.TaxNumber,
            current.LogoPath,
            current.InvoiceFooterNote,
            current.AutoBackupEnabled,
            current.AutoBackupIntervalHours,
            current.BackupRetentionCount,
            emailEnabled,
            emailSmtpHost ?? "",
            emailSmtpPort,
            emailSmtpUsername,
            emailSmtpPassword,
            emailEnableSsl,
            emailFromAddress ?? "",
            emailFromName ?? "نظام إدارة البقالة",
            adminRecipients,
            current.ThermalPrinterEnabled,
            current.ThermalPrinterName,
            current.PrinterPageWidthMm,
            current.PrinterLeftMarginMm,
            current.PrinterRightMarginMm,
            current.PrinterAutoPrint,
            current.PrinterConnectionType,
            current.PrinterIpAddress,
            current.PrinterPort,
            current.PrinterCutPaper,
            current.PrinterOpenCashDrawer,
            current.LoyaltyEnabled,
            current.LoyaltyPointsPerCurrencyUnit,
            current.LoyaltyCurrencyPerPoint,
            current.LoyaltyMinimumPointsToRedeem,
            current.LoyaltyPointsExpiryDays,
            current.WhatsAppEnabled,
            current.WhatsAppPhoneNumberId,
            current.WhatsAppAccessToken,
            current.WhatsAppBusinessAccountId,
            current.WhatsAppApiVersion,
            current.WhatsAppDefaultCountryCode,
            current.WhatsAppSendOnCheckout,
            current.VatEnabled,
            current.VatRate,
            current.GoogleDriveBackupEnabled,
            current.GoogleDriveClientId,
            current.GoogleDriveClientSecret,
            current.WhatsAppOwnerNotificationNumber,
            current.AiAssistantEnabled,
            current.AiProvider,
            current.AiApiKey,
            current.AiModel,
            current.AiBaseUrl,
            current.AiMaxOutputTokens);

        await _settingsService.UpdateAsync(settings, ct);
        TempData["Success"] = "تم حفظ إعدادات البريد الإلكتروني.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateWhatsApp(
        bool whatsAppEnabled, string? whatsAppPhoneNumberId, string? whatsAppAccessToken,
        string? whatsAppBusinessAccountId, string? whatsAppApiVersion, string? whatsAppDefaultCountryCode,
        bool whatsAppSendOnCheckout, string? whatsAppOwnerNotificationNumber,
        CancellationToken ct)
    {
        var current = await _settingsService.GetAsync(ct);

        if (whatsAppEnabled && (string.IsNullOrWhiteSpace(whatsAppPhoneNumberId) || string.IsNullOrWhiteSpace(whatsAppAccessToken)))
        {
            TempData["Error"] = "لتفعيل تكامل واتساب، يجب إدخال معرّف رقم الهاتف (Phone Number ID) ورمز الوصول (Access Token).";
            return RedirectToAction(nameof(Index));
        }

        var settings = new StoreSettingsDto(
            current.StoreName,
            current.StoreAddress,
            current.StorePhone,
            current.StoreEmail,
            current.TaxNumber,
            current.LogoPath,
            current.InvoiceFooterNote,
            current.AutoBackupEnabled,
            current.AutoBackupIntervalHours,
            current.BackupRetentionCount,
            current.EmailEnabled,
            current.EmailSmtpHost,
            current.EmailSmtpPort,
            current.EmailSmtpUsername,
            current.EmailSmtpPassword,
            current.EmailEnableSsl,
            current.EmailFromAddress,
            current.EmailFromName,
            current.EmailAdminRecipients,
            current.ThermalPrinterEnabled,
            current.ThermalPrinterName,
            current.PrinterPageWidthMm,
            current.PrinterLeftMarginMm,
            current.PrinterRightMarginMm,
            current.PrinterAutoPrint,
            current.PrinterConnectionType,
            current.PrinterIpAddress,
            current.PrinterPort,
            current.PrinterCutPaper,
            current.PrinterOpenCashDrawer,
            current.LoyaltyEnabled,
            current.LoyaltyPointsPerCurrencyUnit,
            current.LoyaltyCurrencyPerPoint,
            current.LoyaltyMinimumPointsToRedeem,
            current.LoyaltyPointsExpiryDays,
            whatsAppEnabled,
            whatsAppPhoneNumberId?.Trim() ?? "",
            whatsAppAccessToken?.Trim() ?? "",
            string.IsNullOrWhiteSpace(whatsAppBusinessAccountId) ? null : whatsAppBusinessAccountId.Trim(),
            string.IsNullOrWhiteSpace(whatsAppApiVersion) ? "v20.0" : whatsAppApiVersion.Trim(),
            string.IsNullOrWhiteSpace(whatsAppDefaultCountryCode) ? null : whatsAppDefaultCountryCode.Trim(),
            whatsAppSendOnCheckout,
            current.VatEnabled,
            current.VatRate,
            current.GoogleDriveBackupEnabled,
            current.GoogleDriveClientId,
            current.GoogleDriveClientSecret,
            string.IsNullOrWhiteSpace(whatsAppOwnerNotificationNumber) ? null : whatsAppOwnerNotificationNumber.Trim(),
            current.AiAssistantEnabled,
            current.AiProvider,
            current.AiApiKey,
            current.AiModel,
            current.AiBaseUrl,
            current.AiMaxOutputTokens);

        await _settingsService.UpdateAsync(settings, ct);
        TempData["Success"] = "تم حفظ إعدادات تكامل واتساب.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Sends a short test message to a given number so the admin can confirm the WhatsApp
    /// Cloud API credentials work, without needing a real invoice.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TestWhatsApp(string testPhoneNumber, [FromServices] IWhatsAppService whatsAppService, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(testPhoneNumber))
        {
            TempData["Error"] = "أدخل رقم هاتف لإرسال رسالة تجريبية إليه.";
            return RedirectToAction(nameof(Index));
        }

        var result = await whatsAppService.SendTextAsync(testPhoneNumber, "رسالة تجريبية من نظام إدارة المحل — تكامل واتساب يعمل بنجاح ✅", ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إرسال رسالة الاختبار بنجاح."
            : $"فشل إرسال رسالة الاختبار: {string.Join(" ", result.Errors)}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAi(
        bool aiAssistantEnabled, string? aiProvider, string? aiApiKey, string? aiModel,
        string? aiBaseUrl, int aiMaxOutputTokens,
        CancellationToken ct)
    {
        var current = await _settingsService.GetAsync(ct);

        var provider = string.IsNullOrWhiteSpace(aiProvider) ? "OpenAI" : aiProvider.Trim();
        var isCustom = string.Equals(provider, "Custom", StringComparison.OrdinalIgnoreCase);

        if (aiAssistantEnabled)
        {
            if (string.IsNullOrWhiteSpace(aiModel))
            {
                TempData["Error"] = "لتفعيل المساعد الذكي، يجب إدخال اسم النموذج (Model).";
                return RedirectToAction(nameof(Index));
            }
            if (!isCustom && string.IsNullOrWhiteSpace(aiApiKey))
            {
                TempData["Error"] = "لتفعيل المساعد الذكي مع هذا المزوّد، يجب إدخال مفتاح API.";
                return RedirectToAction(nameof(Index));
            }
            if (isCustom && string.IsNullOrWhiteSpace(aiBaseUrl))
            {
                TempData["Error"] = "لتفعيل المساعد الذكي مع مزوّد مخصّص، يجب إدخال عنوان الخادم (Base URL).";
                return RedirectToAction(nameof(Index));
            }
        }

        var settings = current with
        {
            AiAssistantEnabled = aiAssistantEnabled,
            AiProvider = provider,
            AiApiKey = aiApiKey?.Trim() ?? "",
            AiModel = string.IsNullOrWhiteSpace(aiModel) ? "gpt-4o-mini" : aiModel.Trim(),
            AiBaseUrl = string.IsNullOrWhiteSpace(aiBaseUrl) ? null : aiBaseUrl.Trim(),
            AiMaxOutputTokens = aiMaxOutputTokens <= 0 ? 700 : aiMaxOutputTokens
        };

        await _settingsService.UpdateAsync(settings, ct);
        TempData["Success"] = "تم حفظ إعدادات المساعد الذكي.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Sends a short test question through the configured AI provider so the admin can
    /// confirm the connection/API key work, without leaving the Settings page.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TestAi([FromServices] IAiChatClient aiChatClient, CancellationToken ct)
    {
        if (!aiChatClient.IsEnabled)
        {
            TempData["Error"] = "المساعد الذكي غير مفعّل أو غير مُعد بالكامل بعد. احفظ الإعدادات أولاً.";
            return RedirectToAction(nameof(Index));
        }

        var result = await aiChatClient.CompleteAsync(
            "أنت مساعد اختبار اتصال. أجب بجملة عربية قصيرة واحدة فقط تؤكد أن الاتصال يعمل.",
            "قل: الاتصال يعمل بنجاح.",
            ct);

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"تم الاتصال بنجاح. رد النموذج: {result.Data}"
            : $"فشل الاتصال: {string.Join(" ", result.Errors)}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBackup(string fileName, CancellationToken ct)
    {
        await _backupService.DeleteBackupAsync(fileName, ct);
        TempData["Success"] = "تم حذف النسخة الاحتياطية.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreBackup(string fileName, CancellationToken ct)
    {
        try
        {
            var details = await _backupService.ListBackupDetailsAsync(ct);
            var file = details.FirstOrDefault(f => f.FileName == fileName);
            if (file is null)
            {
                TempData["Error"] = "ملف النسخة الاحتياطية غير موجود.";
                return RedirectToAction(nameof(Index));
            }

            await _backupService.RestoreBackupAsync(file.FullPath, ct);
            TempData["Success"] = "تمت استعادة قاعدة البيانات بنجاح. يُنصح بإعادة تشغيل التطبيق الآن.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"فشلت عملية الاستعادة: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Saves the Client ID/Secret (if provided) then runs the one-time Google sign-in flow -
    /// this opens the system's default browser ON THIS MACHINE for the consent screen and blocks
    /// until the person finishes there, so it can take a few seconds to redirect back.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConnectGoogleDrive(string googleDriveClientId, string? googleDriveClientSecret, CancellationToken ct)
    {
        var current = await _settingsService.GetAsync(ct);
        var clientSecret = string.IsNullOrWhiteSpace(googleDriveClientSecret) ? current.GoogleDriveClientSecret : googleDriveClientSecret.Trim();

        if (string.IsNullOrWhiteSpace(googleDriveClientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            TempData["Error"] = "من فضلك أدخل Client ID و Client Secret أولاً.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _cloudBackupService.ConnectAsync(googleDriveClientId.Trim(), clientSecret, ct);
        if (result.Succeeded)
        {
            // Persist the (possibly newly entered) credentials and turn the feature on now that
            // we've confirmed they work.
            var updated = current with
            {
                GoogleDriveClientId = googleDriveClientId.Trim(),
                GoogleDriveClientSecret = clientSecret,
                GoogleDriveBackupEnabled = true
            };
            await _settingsService.UpdateAsync(updated, ct);
            TempData["Success"] = "تم الاتصال بحساب Google Drive بنجاح.";
        }
        else
        {
            TempData["Error"] = string.Join("؛ ", result.Errors);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DisconnectGoogleDrive(CancellationToken ct)
    {
        await _cloudBackupService.DisconnectAsync(ct);

        var current = await _settingsService.GetAsync(ct);
        await _settingsService.UpdateAsync(current with { GoogleDriveBackupEnabled = false }, ct);

        TempData["Success"] = "تم فصل حساب Google Drive.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<SettingsViewModel> BuildViewModelAsync(CancellationToken ct) => new()
    {
        Store = await _settingsService.GetAsync(ct),
        Backups = await _backupService.ListBackupDetailsAsync(ct),
        BackupDirectory = Environment.ExpandEnvironmentVariables(_backupOptions.CurrentValue.Directory),
        NetworkAddresses = _networkAccessInfoProvider.GetLanAddresses(),
        GoogleDriveConnected = await _cloudBackupService.IsConnectedAsync(ct),
        LicenseStatus = await _licenseService.GetStatusAsync(ct),
        HardwareId = _licenseService.GetHardwareId()
    };
}
