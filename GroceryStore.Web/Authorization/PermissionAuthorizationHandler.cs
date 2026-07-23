using Microsoft.AspNetCore.Authorization;

namespace GroceryStore.Web.Authorization;

public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly IRolePermissionCache _cache;

    public PermissionAuthorizationHandler(IRolePermissionCache cache)
    {
        _cache = cache;
    }

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userRoles = context.User.Claims
            .Where(c => c.Type == System.Security.Claims.ClaimTypes.Role)
            .Select(c => c.Value)
            .ToList();

        foreach (var role in userRoles)
        {
            if (await _cache.RoleHasPermissionAsync(role, requirement.Permission))
            {
                context.Succeed(requirement);
                return;
            }
        }
    }
}
