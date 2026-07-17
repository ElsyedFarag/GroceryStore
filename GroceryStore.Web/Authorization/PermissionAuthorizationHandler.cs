using Microsoft.AspNetCore.Authorization;

namespace GroceryStore.Web.Authorization;

public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userRoles = context.User.Claims
            .Where(c => c.Type == System.Security.Claims.ClaimTypes.Role)
            .Select(c => c.Value);

        if (userRoles.Any(role => RolePermissions.RoleHasPermission(role, requirement.Permission)))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
