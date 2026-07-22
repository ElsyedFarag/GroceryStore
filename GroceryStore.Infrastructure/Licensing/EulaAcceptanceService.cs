using GroceryStore.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace GroceryStore.Infrastructure.Licensing;

/// <summary>
/// Records EULA acceptance in a small local text file next to license.dat
/// (%LOCALAPPDATA%\GroceryStorePOS\eula-accepted.txt), independent of the license token itself.
/// This keeps the consent record readable even by hand, and separate from anything a
/// re-activation, license transfer, or key change might touch.
/// </summary>
public sealed class EulaAcceptanceService : IEulaAcceptanceService
{
    // Bump this if the EULA text (Views/Activation/Index.cshtml) materially changes; a version
    // mismatch is intentionally NOT auto-handled here (that's a legal/business decision, not a
    // technical one) but it's recorded so it's at least visible in the file if ever audited.
    private const string EulaVersion = "1.0";

    private readonly string _eulaFilePath;
    private readonly ILogger<EulaAcceptanceService> _logger;

    public EulaAcceptanceService(ILogger<EulaAcceptanceService> logger)
    {
        _logger = logger;

        var appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GroceryStorePOS");
        Directory.CreateDirectory(appDataDirectory);
        _eulaFilePath = Path.Combine(appDataDirectory, "eula-accepted.txt");
    }

    public bool IsAccepted() => File.Exists(_eulaFilePath);

    public async Task AcceptAsync(CancellationToken ct = default)
    {
        try
        {
            var content =
                $"EulaVersion={EulaVersion}{Environment.NewLine}" +
                $"AcceptedAtUtc={DateTime.UtcNow:O}{Environment.NewLine}" +
                $"HardwareId={HardwareIdProvider.GetHardwareId()}{Environment.NewLine}";

            await File.WriteAllTextAsync(_eulaFilePath, content, ct);
        }
        catch (Exception ex)
        {
            // Don't let a locked/read-only folder block activation entirely over a
            // record-keeping write — log it and let ActivationController proceed regardless;
            // IsAccepted() simply returns false again next launch if this never succeeds,
            // so the checkbox just has to be ticked again rather than the app being stuck.
            _logger.LogError(ex, "Failed to persist EULA acceptance to {Path}.", _eulaFilePath);
        }
    }
}
