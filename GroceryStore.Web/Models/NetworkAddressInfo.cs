namespace GroceryStore.Web.Models;

/// <summary>
/// One network address other devices on the same LAN can use to reach this running
/// instance from a browser, along with a ready-to-scan QR code encoding that same URL.
/// </summary>
public class NetworkAddressInfo
{
    /// <summary>Friendly name of the network adapter this address belongs to (e.g. "Wi-Fi", "Ethernet").</summary>
    public required string AdapterName { get; set; }

    /// <summary>The full URL other devices should open in their browser, e.g. "http://192.168.1.5:8000".</summary>
    public required string Url { get; set; }

    /// <summary>Data-URI (base64 PNG) for an &lt;img src="..."&gt; tag - encodes <see cref="Url"/>.</summary>
    public required string QrCodeDataUri { get; set; }
}
