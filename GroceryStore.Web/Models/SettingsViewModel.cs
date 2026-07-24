using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

public class SettingsViewModel
{
    public required StoreSettingsDto Store { get; set; }
    public required IReadOnlyList<BackupFileDto> Backups { get; set; }
    public string BackupDirectory { get; set; } = string.Empty;

    /// <summary>LAN addresses (with QR codes) other devices on the same network can use to reach this instance.</summary>
    public required IReadOnlyList<NetworkAddressInfo> NetworkAddresses { get; set; }
}
