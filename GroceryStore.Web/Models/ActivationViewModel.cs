using GroceryStore.Application.Interfaces;

namespace GroceryStore.Web.Models;

public class ActivationViewModel
{
    public string LicenseKey { get; set; } = "";
    public string HardwareId { get; set; } = "";
    public LicenseState State { get; set; }
    public bool IsTrial { get; set; }
    public string? ErrorMessage { get; set; }

    /// <summary>Bound from the EULA checkbox on the Activation form. Not persisted as-is —
    /// ActivationController validates it server-side, then records acceptance separately
    /// through IEulaAcceptanceService (which is what actually survives across requests).</summary>
    public bool EulaAccepted { get; set; }
}
