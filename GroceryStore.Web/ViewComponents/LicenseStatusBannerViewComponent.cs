using GroceryStore.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.ViewComponents;

/// <summary>
/// Renders a dismissible-per-session top banner reminding the store owner their trial or paid
/// subscription is about to run out. LicenseGateMiddleware is what actually blocks access once
/// it truly expires — this is purely an earlier, friendlier heads-up so it doesn't come as a
/// surprise mid-shift.
/// </summary>
public class LicenseStatusBannerViewComponent : ViewComponent
{
    private const int WarnWithinDays = 5;

    private readonly ILicenseService _licenseService;

    public LicenseStatusBannerViewComponent(ILicenseService licenseService)
    {
        _licenseService = licenseService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var status = await _licenseService.GetStatusAsync();

        if (status.State != LicenseState.Valid || status.LicenseExpiresAtUtc is not { } expiresAtUtc)
            return Content(string.Empty); // permanent license, or a state LicenseGateMiddleware already handles elsewhere

        var daysLeft = (int)Math.Ceiling((expiresAtUtc - DateTime.UtcNow).TotalDays);
        if (daysLeft > WarnWithinDays)
            return Content(string.Empty);

        return View((status.IsTrial, DaysLeft: Math.Max(daysLeft, 0)));
    }
}
