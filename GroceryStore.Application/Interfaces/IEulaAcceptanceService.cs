namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Tracks whether this machine's operator has accepted the End-User License Agreement shown on
/// the Activation screen. Deliberately separate from ILicenseService: license *validity* is a
/// server-verified, signed fact about the key; EULA *acceptance* is a local consent record with
/// no server round-trip, and must be checkable/settable before a license key has even been
/// entered (a fresh install has neither yet).
/// </summary>
public interface IEulaAcceptanceService
{
    /// <summary>Fully offline check of whatever is recorded locally.</summary>
    bool IsAccepted();

    /// <summary>Records acceptance (current UTC time + which EULA version) locally. Called once,
    /// right before ActivationController hands off to ILicenseService.ActivateAsync.</summary>
    Task AcceptAsync(CancellationToken ct = default);
}
