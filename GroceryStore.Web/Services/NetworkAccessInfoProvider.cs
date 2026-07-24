using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using QRCoder;

namespace GroceryStore.Web.Services;

/// <summary>
/// Builds the list of "http://&lt;lan-ip&gt;:&lt;port&gt;" addresses that other devices on the
/// same local network can use to open this same running instance in their browser, each paired
/// with a QR code image so a phone/tablet can scan instead of typing the address by hand.
/// </summary>
public interface INetworkAccessInfoProvider
{
    IReadOnlyList<NetworkAddressInfo> GetLanAddresses();
}

public sealed class NetworkAccessInfoProvider : INetworkAccessInfoProvider
{
    private readonly IServer _server;

    public NetworkAccessInfoProvider(IServer server)
    {
        _server = server;
    }

    public IReadOnlyList<NetworkAddressInfo> GetLanAddresses()
    {
        var port = GetListeningPort();
        if (port is null)
        {
            return [];
        }

        var results = new List<NetworkAddressInfo>();

        // Only physical, currently-connected adapters (Wi-Fi/Ethernet) - skips loopback,
        // virtual/VPN adapters, and anything not actually up, since those aren't reachable
        // from another device on the shop's network anyway.
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

            foreach (var addressInfo in nic.GetIPProperties().UnicastAddresses)
            {
                if (addressInfo.Address.AddressFamily != AddressFamily.InterNetwork) continue; // IPv4 only
                if (IPAddress.IsLoopback(addressInfo.Address)) continue;

                var ip = addressInfo.Address.ToString();
                var url = $"http://{ip}:{port}";

                results.Add(new NetworkAddressInfo
                {
                    AdapterName = nic.Name,
                    Url = url,
                    QrCodeDataUri = BuildQrCodeDataUri(url)
                });
            }
        }

        return results;
    }

    /// <summary>
    /// Reads the port Kestrel is actually bound to at runtime (works whether it came from
    /// launchSettings.json, an explicit UseUrls call, or the port Electron.NET assigned).
    /// </summary>
    private int? GetListeningPort()
    {
        var addressesFeature = _server.Features.Get<IServerAddressesFeature>();
        foreach (var address in addressesFeature?.Addresses ?? [])
        {
            if (Uri.TryCreate(address, UriKind.Absolute, out var uri))
            {
                return uri.Port;
            }
        }

        return null;
    }

    private static string BuildQrCodeDataUri(string url)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var pngQrCode = new PngByteQRCode(qrCodeData);
        var pngBytes = pngQrCode.GetGraphic(pixelsPerModule: 8);
        return $"data:image/png;base64,{Convert.ToBase64String(pngBytes)}";
    }
}
