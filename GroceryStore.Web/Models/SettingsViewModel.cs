using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;

namespace GroceryStore.Web.Models;

public class SettingsViewModel
{
    public required StoreSettingsDto Store { get; set; }
    public required IReadOnlyList<BackupFileDto> Backups { get; set; }
    public string BackupDirectory { get; set; } = string.Empty;

    /// <summary>LAN addresses (with QR codes) other devices on the same network can use to reach this instance.</summary>
    public required IReadOnlyList<NetworkAddressInfo> NetworkAddresses { get; set; }

    /// <summary>Whether a Google Drive account is currently connected for cloud backup.</summary>
    public bool GoogleDriveConnected { get; set; }

    /// <summary>Current subscription/trial/activation status for this install, shown read-only
    /// in a settings card — actual enforcement lives in LicenseGateMiddleware, this is purely
    /// informational so the store owner knows where they stand without guessing.</summary>
    public required LicenseStatus LicenseStatus { get; set; }

    /// <summary>Shown alongside the status so the owner can quote it to the seller for support/renewal.</summary>
    public string HardwareId { get; set; } = string.Empty;
}
