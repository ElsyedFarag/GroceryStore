using GroceryStore.Application.Interfaces;

namespace GroceryStore.Web.Models;

public class ActivationViewModel
{
    public string LicenseKey { get; set; } = "";
    public string HardwareId { get; set; } = "";
    public LicenseState State { get; set; }
    public string? ErrorMessage { get; set; }
}
