using System.Security.Claims;
using GroceryStore.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace GroceryStore.Web.Authorization;

/// <summary>
/// Adds a "must_change_password" claim to the sign-in cookie on every sign-in / RefreshSignInAsync
/// call, mirroring ApplicationUser.MustChangePassword. ForcePasswordChangeMiddleware reads this
/// claim to decide whether to redirect the request — reading it off the cookie is effectively free,
/// versus a DbContext query on every single request if the middleware queried the database instead.
/// The claim is only ever refreshed at sign-in time, so any code path that flips
/// MustChangePassword (currently just Account/ChangePasswordRequired) must call
/// SignInManager.RefreshSignInAsync afterwards to keep the cookie in sync.
/// </summary>
public class AppUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    public const string MustChangePasswordClaimType = "must_change_password";

    public AppUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor)
        : base(userManager, roleManager, optionsAccessor)
    {
    }

    public override async Task<ClaimsPrincipal> CreateAsync(ApplicationUser user)
    {
        var principal = await base.CreateAsync(user);

        ((ClaimsIdentity)principal.Identity!).AddClaim(
            new Claim(MustChangePasswordClaimType, user.MustChangePassword ? "true" : "false"));

        return principal;
    }
}
