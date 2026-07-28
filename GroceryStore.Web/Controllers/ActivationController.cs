using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

// Deliberately NOT [Authorize] — a fresh, unlicensed install has no logged-in user yet, and
// LicenseGateMiddleware is what actually keeps every other route unreachable until activated.
public class ActivationController : Controller
{
    private readonly ILicenseService _licenseService;
    private readonly IEulaAcceptanceService _eulaService;

    public ActivationController(ILicenseService licenseService, IEulaAcceptanceService eulaService)
    {
        _licenseService = licenseService;
        _eulaService = eulaService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var status = await _licenseService.GetStatusAsync(ct);
        if (status.State == LicenseState.Valid)
            return RedirectToAction("Index", "Home");

        return View(new ActivationViewModel
        {
            HardwareId = _licenseService.GetHardwareId(),
            State = status.State,
            IsTrial = status.IsTrial,
            // Pre-check for a machine that already accepted once (e.g. re-activating an
            // expired key) — the full text is still shown, it just doesn't block the form again.
            EulaAccepted = _eulaService.IsAccepted()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(ActivationViewModel model, CancellationToken ct)
    {
        model.HardwareId = _licenseService.GetHardwareId();

        // Server-side gate — the client-side "disable the button until checked" JS is a
        // convenience, not the actual enforcement. Skipped entirely if this machine already has
        // a recorded acceptance, so a customer reactivating a renewed key isn't asked again.
        if (!model.EulaAccepted && !_eulaService.IsAccepted())
        {
            model.ErrorMessage = "يجب قراءة اتفاقية ترخيص المستخدم النهائي والموافقة عليها قبل المتابعة.";
            return View("Index", model);
        }

        if (string.IsNullOrWhiteSpace(model.LicenseKey))
        {
            model.ErrorMessage = "من فضلك أدخل مفتاح الترخيص.";
            return View("Index", model);
        }

        // Record consent as soon as it's validated — independent of whether this particular
        // license key turns out to be valid, since agreeing to the terms of use isn't
        // conditional on the key working.
        if (!_eulaService.IsAccepted())
            await _eulaService.AcceptAsync(ct);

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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartTrial(ActivationViewModel model, CancellationToken ct)
    {
        model.HardwareId = _licenseService.GetHardwareId();
        model.State = LicenseState.Invalid;

        if (!model.EulaAccepted && !_eulaService.IsAccepted())
        {
            model.ErrorMessage = "يجب قراءة اتفاقية ترخيص المستخدم النهائي والموافقة عليها قبل المتابعة.";
            return View("Index", model);
        }

        if (!_eulaService.IsAccepted())
            await _eulaService.AcceptAsync(ct);

        var (success, error) = await _licenseService.StartTrialAsync(ct);
        if (success)
            return RedirectToAction("Index", "Home");

        model.ErrorMessage = error switch
        {
            "trial_already_used" => "تم استخدام الفترة التجريبية المجانية على هذا الجهاز من قبل. أدخل مفتاح ترخيص للمتابعة.",
            "no_connection" => "تعذر الاتصال بسيرفر التفعيل لبدء الفترة التجريبية. تأكد من اتصال الإنترنت وحاول مرة أخرى.",
            _ => "تعذر بدء الفترة التجريبية. حاول مرة أخرى أو تواصل مع البائع."
        };
        return View("Index", model);
    }
}
