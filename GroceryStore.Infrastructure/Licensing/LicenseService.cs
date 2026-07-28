using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.Licensing;

/// <summary>
/// Local-first license gatekeeper.
///
/// The cached token (license.dat, saved under %LOCALAPPDATA%\GroceryStorePOS) is signed by
/// the license server's RSA private key. This class only ever holds the PUBLIC key, so it can
/// verify a token is genuine but can never mint one itself — editing the file by hand, or
/// copying it from another PC, fails signature or hardware-id verification respectively.
/// </summary>
public sealed class LicenseService : ILicenseService
{
    private readonly LicenseOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<LicenseService> _logger;
    private readonly string _licenseFilePath;
    private readonly RSA _publicKey;

    public LicenseService(IOptions<LicenseOptions> options, IHttpClientFactory httpClientFactory, ILogger<LicenseService> logger)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;

        var appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GroceryStorePOS");
        Directory.CreateDirectory(appDataDirectory);
        _licenseFilePath = Path.Combine(appDataDirectory, "license.dat");

        _publicKey = RSA.Create();
        if (!string.IsNullOrWhiteSpace(_options.ServerPublicKey))
        {
            try
            {
                _publicKey.ImportFromPem(_options.ServerPublicKey);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Licensing:ServerPublicKey in appsettings.json is not a valid PEM public key.");
            }
        }
    }

    public string GetHardwareId() => HardwareIdProvider.GetHardwareId();

    public async Task<string?> GetLicenseKeyAsync(CancellationToken ct = default)
    {
        var token = await LoadAndVerifyTokenAsync(ct);
        return token?.LicenseKey;
    }

    public async Task<LicenseStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var token = await LoadAndVerifyTokenAsync(ct);
        if (token is null) return new LicenseStatus(LicenseState.Invalid, null, null);

        if (!string.Equals(token.HardwareId, GetHardwareId(), StringComparison.Ordinal))
            return new LicenseStatus(LicenseState.Invalid, null, null);

        if (token.LicenseExpiresAtUtc is { } licExp && licExp < DateTime.UtcNow)
            return new LicenseStatus(LicenseState.Expired, token.CustomerName, token.LicenseExpiresAtUtc, token.IsTrial);

        if (token.TokenValidUntilUtc < DateTime.UtcNow)
            return new LicenseStatus(LicenseState.NeedsOnlineRefresh, token.CustomerName, token.LicenseExpiresAtUtc, token.IsTrial);

        return new LicenseStatus(LicenseState.Valid, token.CustomerName, token.LicenseExpiresAtUtc, token.IsTrial);
    }

    public async Task<(bool Success, string? Error)> ActivateAsync(string licenseKey, CancellationToken ct = default)
    {
        licenseKey = licenseKey.Trim().ToUpperInvariant();
        try
        {
            var client = _httpClientFactory.CreateClient(nameof(LicenseService));
            var response = await client.PostAsJsonAsync($"{_options.ServerUrl.TrimEnd('/')}/api/activate",
                new { licenseKey, hardwareId = GetHardwareId() }, ct);

            if (!response.IsSuccessStatusCode)
                return (false, await MapErrorAsync(response, ct));

            var raw = await response.Content.ReadFromJsonAsync<RawToken>(cancellationToken: ct);
            if (raw is null) return (false, "server_error");

            if (!TryVerifyAndParse(raw, out var token) || token is null)
                return (false, "server_error");

            await File.WriteAllTextAsync(_licenseFilePath, JsonSerializer.Serialize(raw), ct);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "License activation failed (likely no internet connection).");
            return (false, "no_connection");
        }
    }

    public async Task<(bool Success, string? Error)> StartTrialAsync(CancellationToken ct = default)
    {
        try
        {
            var client = _httpClientFactory.CreateClient(nameof(LicenseService));
            var response = await client.PostAsJsonAsync($"{_options.ServerUrl.TrimEnd('/')}/api/trial/start",
                new { hardwareId = GetHardwareId() }, ct);

            if (!response.IsSuccessStatusCode)
                return (false, await MapErrorAsync(response, ct));

            var raw = await response.Content.ReadFromJsonAsync<RawToken>(cancellationToken: ct);
            if (raw is null) return (false, "server_error");

            if (!TryVerifyAndParse(raw, out var token) || token is null)
                return (false, "server_error");

            await File.WriteAllTextAsync(_licenseFilePath, JsonSerializer.Serialize(raw), ct);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Trial start failed (likely no internet connection).");
            return (false, "no_connection");
        }
    }

    public async Task TryRefreshAsync(CancellationToken ct = default)
    {
        try
        {
            var token = await LoadAndVerifyTokenAsync(ct);
            if (token is null) return; // nothing to refresh, ActivateAsync hasn't run yet

            var client = _httpClientFactory.CreateClient(nameof(LicenseService));
            var response = await client.PostAsJsonAsync($"{_options.ServerUrl.TrimEnd('/')}/api/validate",
                new { licenseKey = token.LicenseKey, hardwareId = GetHardwareId() }, ct);

            if (!response.IsSuccessStatusCode)
            {
                // Revoked or reassigned to another machine server-side: drop the local token so
                // GetStatusAsync stops trusting it, even though it's still "cryptographically valid".
                var shouldRevokeLocally = response.StatusCode is System.Net.HttpStatusCode.Forbidden
                    or System.Net.HttpStatusCode.Conflict or System.Net.HttpStatusCode.NotFound;
                if (shouldRevokeLocally && File.Exists(_licenseFilePath))
                {
                    File.Delete(_licenseFilePath);
                }
                return;
            }

            var raw = await response.Content.ReadFromJsonAsync<RawToken>(cancellationToken: ct);
            if (raw is not null && TryVerifyAndParse(raw, out _))
            {
                await File.WriteAllTextAsync(_licenseFilePath, JsonSerializer.Serialize(raw), ct);
            }
        }
        catch (Exception ex)
        {
            // No internet or server unreachable — perfectly normal for an offline POS. The
            // cached token just keeps counting down its existing rolling-validity window.
            _logger.LogDebug(ex, "License refresh skipped (offline).");
        }
    }

    private async Task<TokenPayload?> LoadAndVerifyTokenAsync(CancellationToken ct)
    {
        if (!File.Exists(_licenseFilePath)) return null;
        try
        {
            var json = await File.ReadAllTextAsync(_licenseFilePath, ct);
            var raw = JsonSerializer.Deserialize<RawToken>(json);
            if (raw is null) return null;
            return TryVerifyAndParse(raw, out var token) ? token : null;
        }
        catch
        {
            return null; // corrupted/tampered file -> treat as no license
        }
    }

    private bool TryVerifyAndParse(RawToken raw, out TokenPayload? token)
    {
        token = null;
        try
        {
            var payloadBytes = Convert.FromBase64String(raw.payload);
            var signature = Convert.FromBase64String(raw.signature);

            var verified = _publicKey.VerifyData(payloadBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            if (!verified) return false;

            token = JsonSerializer.Deserialize<TokenPayload>(payloadBytes,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            return token is not null;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<string> MapErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ErrorBody>(cancellationToken: ct);
            return body?.error ?? "server_error";
        }
        catch
        {
            return "server_error";
        }
    }

    private record RawToken(string payload, string signature);
    private record ErrorBody(string? error);

    private record TokenPayload(
        string LicenseKey,
        string HardwareId,
        string CustomerName,
        DateTime IssuedAtUtc,
        DateTime? LicenseExpiresAtUtc,
        DateTime TokenValidUntilUtc,
        bool IsTrial = false);
}
