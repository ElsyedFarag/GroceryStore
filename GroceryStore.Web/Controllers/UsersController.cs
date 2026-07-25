using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Extensions;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.UsersManagement)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public UsersController(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var users = _userManager.Users.ToList();
        var model = new List<UserListItemViewModel>();

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            model.Add(new UserListItemViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                UserName = user.UserName,
                Email = user.Email,
                IsActive = user.IsActive,
                TwoFactorEnabled = user.TwoFactorEnabled,
                Roles = roles.ToList()
            });
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);

        TempData["Success"] = $"تم {(user.IsActive ? "تفعيل" : "تعطيل")} الحساب.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Account-recovery escape hatch: if a user is locked out because they lost access to the
    /// WhatsApp number their 2FA codes go to (or the store's WhatsApp integration itself is
    /// down), an Admin can force their 2FA off here so they can sign in with just their password
    /// again — without needing that WhatsApp number at all.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetTwoFactor(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.TwoFactorEnabled = false;
        await _userManager.UpdateAsync(user);

        TempData["Success"] = $"تم إيقاف التحقق بخطوتين لحساب {user.FullName}. ينصح بإبلاغه بإعادة تفعيله برقم واتساب صحيح.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Changing a user's role is Admin-only. This entire controller already requires
    // Permissions.UsersManagement, so reaching this action at all means the caller is an Admin
    // (or whoever holds that permission) — a normal user's own Profile page has no Role field. ----

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string id, string role)
    {
        if (!Roles.All.Contains(role))
        {
            TempData["Error"] = "دور غير صالح.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var currentRoles = await _userManager.GetRolesAsync(user);

        if (currentRoles.Contains(role) && currentRoles.Count == 1)
        {
            TempData["Success"] = "لم يتغيّر الدور.";
            return RedirectToAction(nameof(Index));
        }

        var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded)
        {
            TempData["Error"] = "تعذر تحديث دور المستخدم.";
            return RedirectToAction(nameof(Index));
        }

        await _userManager.AddToRoleAsync(user, role);

        TempData["Success"] = $"تم تحديث دور المستخدم '{user.UserName}' إلى '{role.ToArabicRoleName()}'.";
        return RedirectToAction(nameof(Index));
    }
}
