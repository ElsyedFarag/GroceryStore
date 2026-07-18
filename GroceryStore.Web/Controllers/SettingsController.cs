using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Infrastructure.Settings;
using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Models;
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

    public SettingsController(
        IAppSettingsService settingsService,
        IDatabaseBackupService backupService,
        IOptionsMonitor<BackupOptions> backupOptions,
        IFileStorageService fileStorage)
    {
        _settingsService = settingsService;
        _backupService = backupService;
        _backupOptions = backupOptions;
        _fileStorage = fileStorage;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await BuildViewModelAsync(ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateGeneral(
        string storeName, string? storeAddress, string? storePhone, string? storeEmail,
        string? taxNumber, string? invoiceFooterNote, IFormFile? logoFile, bool removeLogo,
        bool autoBackupEnabled, int autoBackupIntervalHours, int backupRetentionCount,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(storeName))
        {
            TempData["Error"] = "اسم النظام مطلوب.";
            return RedirectToAction(nameof(Index));
        }

        var current = await _settingsService.GetAsync(ct);
        var logoPath = current.LogoPath;

        if (logoFile is { Length: > 0 })
        {
            if (!string.IsNullOrWhiteSpace(logoPath))
                await _fileStorage.DeleteAsync(logoPath, ct);

            await using var stream = logoFile.OpenReadStream();
            logoPath = await _fileStorage.SaveAsync(stream, logoFile.FileName, "store", ct);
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
            Math.Clamp(backupRetentionCount, 1, 365));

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

    private async Task<SettingsViewModel> BuildViewModelAsync(CancellationToken ct) => new()
    {
        Store = await _settingsService.GetAsync(ct),
        Backups = await _backupService.ListBackupDetailsAsync(ct),
        BackupDirectory = _backupOptions.CurrentValue.Directory
    };
}
