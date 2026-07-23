using GroceryStore.Application.Interfaces;
using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>
/// Lets an Admin decide which of the fixed permission keys (RolePermissions.AllPermissions) each
/// role is granted. Deliberately gated with [Authorize(Roles = Roles.Admin)] — a hardcoded role
/// check — rather than a Permissions.* policy: if this screen were itself gated by a DB-editable
/// permission, a bad edit here could lock every account (including Admins) out of the one screen
/// that could fix it. The role "Admin" always exists and is assigned outside this system (Identity
/// role membership, managed from Users management), so it can't be revoked through this screen.
/// </summary>
[Authorize(Roles = Roles.Admin)]
public class RolePermissionsController : Controller
{
    private readonly IRolePermissionService _rolePermissionService;
    private readonly IRolePermissionCache _cache;

    public RolePermissionsController(IRolePermissionService rolePermissionService, IRolePermissionCache cache)
    {
        _rolePermissionService = rolePermissionService;
        _cache = cache;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var current = await _rolePermissionService.GetAllAsync(ct);

        var model = new RolePermissionsMatrixViewModel
        {
            Roles = Roles.All,
            Permissions = RolePermissions.AllPermissions.ToList(),
            Labels = RolePermissions.Labels,
            Grants = Roles.All.ToDictionary(
                role => role,
                role => current.TryGetValue(role, out var perms) ? perms.ToHashSet() : new HashSet<string>())
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Dictionary<string, List<string>> grants, CancellationToken ct)
    {
        // Roles that end up with zero checkboxes ticked don't appear as a key in the posted
        // dictionary at all (an empty <select multiple>/checkbox group just isn't submitted), so
        // iterate over the known role list rather than the posted keys — otherwise "uncheck every
        // permission for Cashier" would silently do nothing instead of clearing them.
        foreach (var role in Roles.All)
        {
            var permissions = grants.TryGetValue(role, out var list) ? list : new List<string>();

            // The Admin role's SettingsManagement/UsersManagement combo is what makes this very
            // screen reachable in practice — Admin is otherwise still hard-gated by role above, but
            // stripping Admin down to nothing would be a confusing footgun, so guard against it
            // rather than silently allow a self-lockout of every OTHER admin-only screen.
            if (role == Roles.Admin && permissions.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "لا يمكن ترك دور Admin بدون أي صلاحيات.");
                continue;
            }

            await _rolePermissionService.SetRolePermissionsAsync(role, permissions, ct);
        }

        _cache.Invalidate();

        if (!ModelState.IsValid)
        {
            var model = await BuildModelAsync(ct);
            return View(nameof(Index), model);
        }

        TempData["Success"] = "تم حفظ الصلاحيات بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<RolePermissionsMatrixViewModel> BuildModelAsync(CancellationToken ct)
    {
        var current = await _rolePermissionService.GetAllAsync(ct);
        return new RolePermissionsMatrixViewModel
        {
            Roles = Roles.All,
            Permissions = RolePermissions.AllPermissions.ToList(),
            Labels = RolePermissions.Labels,
            Grants = Roles.All.ToDictionary(
                role => role,
                role => current.TryGetValue(role, out var perms) ? perms.ToHashSet() : new HashSet<string>())
        };
    }
}

public class RolePermissionsMatrixViewModel
{
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Permissions { get; set; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, string> Labels { get; set; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, HashSet<string>> Grants { get; set; } = new Dictionary<string, HashSet<string>>();
}
