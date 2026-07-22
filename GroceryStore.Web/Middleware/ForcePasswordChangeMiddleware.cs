using GroceryStore.Web.Authorization;

namespace GroceryStore.Web.Middleware;

/// <summary>
/// Runs after authentication (needs HttpContext.User to be populated). If the signed-in user has
/// "must_change_password" = true on their auth cookie — set for the seeded default Admin account,
/// or by an Admin resetting someone's password — every request is redirected to
/// /Account/ChangePasswordRequired, the same way LicenseGateMiddleware locks everything behind
/// /Activation until the machine is licensed. This closes the gap where a forced-change flag was
/// only checked once at login: without it, a user could just navigate straight past the prompt.
/// </summary>
public class ForcePasswordChangeMiddleware
{
    private readonly RequestDelegate _next;

    // Must stay reachable while a password change is pending: the change-password screen itself,
    // logout (so a user can bail out and sign back in later), and static assets it needs to render.
    private static readonly string[] AllowedPrefixes =
    [
        "/account/changepasswordrequired",
        "/account/logout",
        "/css", "/js", "/lib", "/sweetalert2", "/images", "/favicon"
    ];

    public ForcePasswordChangeMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";

        if (context.User.Identity?.IsAuthenticated != true
            || AllowedPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        var mustChange = context.User.Claims.Any(c =>
            c.Type == AppUserClaimsPrincipalFactory.MustChangePasswordClaimType && c.Value == "true");

        if (!mustChange)
        {
            await _next(context);
            return;
        }

        // The POS Checkout/PrintThermal/etc. endpoints are called via fetch() and expect JSON,
        // not an HTML redirect they'd have no way to follow — fail those clearly instead.
        if (context.Request.Headers.Accept.Any(h => h?.Contains("application/json") == true)
            || string.Equals(context.Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { error = "يجب تغيير كلمة المرور قبل المتابعة." });
            return;
        }

        context.Response.Redirect("/Account/ChangePasswordRequired");
    }
}
