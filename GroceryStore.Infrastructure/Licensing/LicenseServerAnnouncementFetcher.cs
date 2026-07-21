using System.Net.Http.Json;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.Licensing;

/// <summary>
/// Calls GroceryStore.LicenseServer's public GET /api/announcements endpoint to pick up any
/// message the app owner (you) posted for this customer specifically, or for everyone. Purely
/// best-effort: any failure (offline, not activated yet, server down) just returns an empty
/// list rather than throwing, so it never disrupts the app.
/// </summary>
public class LicenseServerAnnouncementFetcher : IOwnerAnnouncementFetcher
{
    private readonly ILicenseService _licenseService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly LicenseOptions _options;
    private readonly ILogger<LicenseServerAnnouncementFetcher> _logger;

    public LicenseServerAnnouncementFetcher(
        ILicenseService licenseService,
        IHttpClientFactory httpClientFactory,
        IOptions<LicenseOptions> options,
        ILogger<LicenseServerAnnouncementFetcher> logger)
    {
        _licenseService = licenseService;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<OwnerAnnouncementDto>> FetchActiveAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ServerUrl))
            return Array.Empty<OwnerAnnouncementDto>();

        var licenseKey = await _licenseService.GetLicenseKeyAsync(ct);
        if (string.IsNullOrWhiteSpace(licenseKey))
            return Array.Empty<OwnerAnnouncementDto>(); // not activated yet — nothing to ask the server for

        try
        {
            var client = _httpClientFactory.CreateClient(nameof(LicenseServerAnnouncementFetcher));
            var url = $"{_options.ServerUrl.TrimEnd('/')}/api/announcements?licenseKey={Uri.EscapeDataString(licenseKey)}";
            var response = await client.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode) return Array.Empty<OwnerAnnouncementDto>();

            var raw = await response.Content.ReadFromJsonAsync<List<RawAnnouncement>>(cancellationToken: ct);
            if (raw is null) return Array.Empty<OwnerAnnouncementDto>();

            return raw.Select(a => new OwnerAnnouncementDto(a.id, a.message, a.createdAtUtc, a.expiresAtUtc)).ToList();
        }
        catch (Exception ex)
        {
            // No internet or server unreachable — perfectly normal; try again next poll.
            _logger.LogDebug(ex, "Owner announcement fetch skipped (offline or server unreachable).");
            return Array.Empty<OwnerAnnouncementDto>();
        }
    }

    private record RawAnnouncement(int id, string message, DateTime createdAtUtc, DateTime? expiresAtUtc);
}
