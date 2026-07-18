using GroceryStore.Application.Interfaces;

namespace GroceryStore.Web.Middleware;

/// <summary>
/// Runs before routing on every request. If this machine doesn't have a valid, signed license
/// token, every request is redirected to /Activation regardless of what was asked for — so
/// there's no controller/view anywhere in the app that's reachable without activating first.
/// </summary>
public class LicenseGateMiddleware
{
    private readonly RequestDelegate _next;

    // Paths that must stay reachable even while unlicensed: the activation screen itself,
    // its POST endpoint, and the static assets it needs to render (css/js/images).
    private static readonly string[] AllowedPrefixes =
    [
        "/activation",
        "/css", "/js", "/lib", "/sweetalert2", "/images", "/favicon", "/uploads"
    ];

    public LicenseGateMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, ILicenseService licenseService)
    {
        var path = context.Request.Path.Value ?? "";
        if (AllowedPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        var status = await licenseService.GetStatusAsync(context.RequestAborted);
        if (status.State == Application.Interfaces.LicenseState.Valid)
        {
            await _next(context);
            return;
        }

        // NeedsOnlineRefresh: give the background refresh job a chance rather than blocking
        // immediately — only send to the activation screen once it's actually unresolvable.
        if (status.State == Application.Interfaces.LicenseState.NeedsOnlineRefresh)
        {
            await licenseService.TryRefreshAsync(context.RequestAborted);
            status = await licenseService.GetStatusAsync(context.RequestAborted);
            if (status.State == Application.Interfaces.LicenseState.Valid)
            {
                await _next(context);
                return;
            }
        }

        context.Response.Redirect("/Activation");
    }
}
