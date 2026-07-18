using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

// Deliberately NOT [Authorize] — a fresh, unlicensed install has no logged-in user yet, and
// LicenseGateMiddleware is what actually keeps every other route unreachable until activated.
public class ActivationController : Controller
{
    private readonly ILicenseService _licenseService;

    public ActivationController(ILicenseService licenseService) => _licenseService = licenseService;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var status = await _licenseService.GetStatusAsync(ct);
        if (status.State == LicenseState.Valid)
            return RedirectToAction("Index", "Home");

        return View(new ActivationViewModel
        {
            HardwareId = _licenseService.GetHardwareId(),
            State = status.State
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(ActivationViewModel model, CancellationToken ct)
    {
        model.HardwareId = _licenseService.GetHardwareId();

        if (string.IsNullOrWhiteSpace(model.LicenseKey))
        {
            model.ErrorMessage = "من فضلك أدخل مفتاح الترخيص.";
            return View("Index", model);
        }

        var (success, error) = await _licenseService.ActivateAsync(model.LicenseKey, ct);
        if (success)
            return RedirectToAction("Index", "Home");

        model.ErrorMessage = error switch
        {
            "invalid_key" => "مفتاح الترخيص غير صحيح.",
            "revoked" => "تم إلغاء هذا الترخيص. تواصل مع البائع.",
            "expired" => "انتهت صلاحية هذا الترخيص.",
            "already_activated_elsewhere" => "هذا المفتاح مفعّل بالفعل على جهاز آخر. لنقل الترخيص لجهاز جديد تواصل مع البائع.",
            "no_connection" => "تعذر الاتصال بسيرفر التفعيل. تأكد من اتصال الإنترنت وحاول مرة أخرى.",
            _ => "حدث خطأ أثناء التفعيل. حاول مرة أخرى أو تواصل مع البائع."
        };
        return View("Index", model);
    }
}
