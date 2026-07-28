namespace GroceryStore.Application.Interfaces;

public enum LicenseState
{
    /// <summary>No license activated on this machine yet.</summary>
    NotActivated,
    /// <summary>Valid, signed, non-expired license present. App may run.</summary>
    Valid,
    /// <summary>The cached token's rolling validity window ran out and the app couldn't
    /// reach the license server to refresh it. The app should ask for an internet connection.</summary>
    NeedsOnlineRefresh,
    /// <summary>The license's own expiry date (e.g. yearly subscription) has passed.</summary>
    Expired,
    /// <summary>Locally stored license file is missing, corrupted, or fails signature
    /// verification — i.e. it was tampered with or copied from a different install.</summary>
    Invalid
}

public record LicenseStatus(LicenseState State, string? CustomerName, DateTime? LicenseExpiresAtUtc, bool IsTrial = false);

/// <summary>
/// Client-side gatekeeper for the per-install activation system. Implemented in
/// Infrastructure. See GroceryStore.LicenseServer for the server half.
/// </summary>
public interface ILicenseService
{
    /// <summary>Fast, fully offline check of whatever is cached locally. Call this on every
    /// request/startup — it never hits the network.</summary>
    Task<LicenseStatus> GetStatusAsync(CancellationToken ct = default);

    /// <summary>Activates this machine with a license key the customer received from the
    /// seller. Requires internet. Persists a signed token locally on success.</summary>
    Task<(bool Success, string? Error)> ActivateAsync(string licenseKey, CancellationToken ct = default);

    /// <summary>Requests a 30-day free trial for this machine — no license key needed. Requires
    /// internet (the license server is the only thing that can tell whether this exact hardware
    /// id has already had a trial, which is what stops "reinstall for a new trial"). Persists a
    /// signed token locally on success, exactly like ActivateAsync.</summary>
    Task<(bool Success, string? Error)> StartTrialAsync(CancellationToken ct = default);

    /// <summary>Best-effort background refresh against the license server (extends the
    /// rolling offline-validity window). Safe to call even with no internet — fails silently.</summary>
    Task TryRefreshAsync(CancellationToken ct = default);

    /// <summary>Stable identifier for the current machine, shown to the user on the
    /// activation screen so they can quote it to support if needed.</summary>
    string GetHardwareId();

    /// <summary>The license key cached locally from the last successful activate/refresh, if
    /// any — used by IOwnerAnnouncementFetcher to ask the license server for messages targeted
    /// at this specific install. Returns null if never activated (fully offline install, or
    /// activation hasn't happened yet).</summary>
    Task<string?> GetLicenseKeyAsync(CancellationToken ct = default);
}
