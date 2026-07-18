using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;

namespace GroceryStore.Infrastructure.Licensing;

/// <summary>
/// Builds a fingerprint for the current machine that's stable across app restarts/reinstalls
/// but changes if the app is copied to a different PC — which is exactly what a license needs
/// to bind to. No single signal is perfectly reliable on its own, so this combines a few and
/// hashes them together.
/// </summary>
public static class HardwareIdProvider
{
    public static string GetHardwareId()
    {
        var parts = new StringBuilder();

        parts.Append(GetWindowsMachineGuid());
        parts.Append('|');
        parts.Append(GetFirstPhysicalMacAddress());
        parts.Append('|');
        parts.Append(Environment.MachineName);
        parts.Append('|');
        parts.Append(Environment.ProcessorCount);

        var bytes = Encoding.UTF8.GetBytes(parts.ToString());
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash)[..32]; // 32 hex chars is plenty and stays short/typeable
    }

    /// <summary>Windows assigns a MachineGuid at install time under HKLM\SOFTWARE\Microsoft\Cryptography.
    /// It survives reboots and most reinstalls of the app itself, and doesn't require admin rights
    /// to read — one of the most reliable single signals available without extra dependencies.</summary>
    private static string GetWindowsMachineGuid()
    {
        try
        {
            if (!OperatingSystem.IsWindows()) return "";
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            return key?.GetValue("MachineGuid") as string ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static string GetFirstPhysicalMacAddress()
    {
        try
        {
            var nic = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && n.OperationalStatus != OperationalStatus.Unknown
                    && n.GetPhysicalAddress().GetAddressBytes().Length > 0)
                .OrderBy(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 0 : 1)
                .FirstOrDefault();
            return nic?.GetPhysicalAddress().ToString() ?? "";
        }
        catch
        {
            return "";
        }
    }
}
