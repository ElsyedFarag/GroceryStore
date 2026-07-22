using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GroceryStore.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // Allow sign-in with either username or email.
        var user = await _userManager.FindByNameAsync(model.UserNameOrEmail)
                   ?? await _userManager.FindByEmailAsync(model.UserNameOrEmail);

        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "بيانات الدخول غير صحيحة أو الحساب غير مفعل.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(user.UserName!, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
            return LocalRedirectOrHome(model.ReturnUrl);

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "الحساب مقفل مؤقتاً بسبب محاولات دخول فاشلة متكررة.");
        else
            ModelState.AddModelError(string.Empty, "بيانات الدخول غير صحيحة.");

        return View(model);
    }

    // ---- Forced password change (seeded default Admin account, or any user an Admin has
    // flagged via ApplicationUser.MustChangePassword). ForcePasswordChangeMiddleware redirects
    // every other request here until this is completed, so this action itself must stay reachable
    // regardless of the flag — it doesn't check/enforce MustChangePassword, only clears it. ----

    [Authorize]
    [HttpGet]
    public IActionResult ChangePasswordRequired() => View(new ForceChangePasswordViewModel());

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePasswordRequired(ForceChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        // RemovePasswordAsync + AddPasswordAsync (rather than ChangePasswordAsync) since we
        // deliberately don't collect/verify the current password on this screen — see
        // ForceChangePasswordViewModel's doc comment.
        var removeResult = await _userManager.RemovePasswordAsync(user);
        if (!removeResult.Succeeded)
        {
            foreach (var error in removeResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        var addResult = await _userManager.AddPasswordAsync(user, model.NewPassword);
        if (!addResult.Succeeded)
        {
            foreach (var error in addResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        user.MustChangePassword = false;
        await _userManager.UpdateAsync(user);

        // Reissues the auth cookie via AppUserClaimsPrincipalFactory, which re-reads
        // MustChangePassword and stamps must_change_password=false — this is what actually lets
        // ForcePasswordChangeMiddleware let the next request through.
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "تم تغيير كلمة المرور بنجاح.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    /// <summary>
    /// Re-verifies the current user's password to dismiss the idle auto-lock overlay
    /// (see _AutoLockScript.cshtml). Deliberately does NOT sign the user out — it only confirms
    /// "this is still you" so an unattended POS can be locked without losing the in-progress
    /// sale/shift. It DOES clear the server-side lock flag in Session, since relying on the
    /// client-side JS state alone let a page reload dismiss the overlay without a password.
    /// </summary>
    private const string LockSessionKey = "AccountLocked";

    /// <summary>
    /// Called by the idle timer in _AutoLockScript.cshtml when the terminal has been inactive.
    /// Marks the session as locked server-side so a page reload (or opening a new tab) re-shows
    /// the lock overlay instead of silently resuming — this is the fix for the bypass where
    /// refreshing the page dismissed the lock without a password.
    /// </summary>
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public IActionResult Lock()
    {
        HttpContext.Session.SetString(LockSessionKey, "1");
        return Json(new { success = true });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Unlock([FromForm] string password)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
            return Json(new { success = false });

        var passwordValid = await _userManager.CheckPasswordAsync(user, password ?? string.Empty);
        if (passwordValid)
            HttpContext.Session.Remove(LockSessionKey);

        return Json(new { success = passwordValid });
    }

    // ---- Admin-only: create Cashier/StoreKeeper/Admin accounts ----

    [Authorize(Policy = Permissions.UsersManagement)]
    [HttpGet]
    public IActionResult Register() => View(new RegisterUserViewModel());

    [Authorize(Policy = Permissions.UsersManagement)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterUserViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (!Roles.All.Contains(model.Role))
        {
            ModelState.AddModelError(nameof(model.Role), "دور غير صالح.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.UserName,
            Email = model.Email,
            FullName = model.FullName,
            IsActive = true,
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);

        TempData["Success"] = $"تم إنشاء الحساب '{model.UserName}' بنجاح.";
        return RedirectToAction(nameof(Register));
    }

    // ---- Self-service: any authenticated user can view/edit their OWN data and password.
    // No policy restriction here on purpose — every user (Admin/Cashier/StoreKeeper) may reach this.
    // Role is never editable from here; that stays exclusively in UsersController behind
    // Permissions.UsersManagement (Admin-only). ----

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        var roles = await _userManager.GetRolesAsync(user);
        var model = new ProfileViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email,
            Roles = roles.ToList()
        };
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        // Reload roles for redisplay regardless of outcome (view needs them; also guards
        // against any attempt to smuggle a Role value in since the model has none to bind).
        model.Id = user.Id;
        model.Roles = (await _userManager.GetRolesAsync(user)).ToList();

        if (!ModelState.IsValid)
            return View(model);

        // Username uniqueness check (excluding self)
        var existingByName = await _userManager.FindByNameAsync(model.UserName);
        if (existingByName is not null && existingByName.Id != user.Id)
        {
            ModelState.AddModelError(nameof(model.UserName), "اسم المستخدم هذا مستخدم بالفعل.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.Email))
        {
            var existingByEmail = await _userManager.FindByEmailAsync(model.Email);
            if (existingByEmail is not null && existingByEmail.Id != user.Id)
            {
                ModelState.AddModelError(nameof(model.Email), "البريد الإلكتروني هذا مستخدم بالفعل.");
                return View(model);
            }
        }

        user.FullName = model.FullName;

        var setUserNameResult = await _userManager.SetUserNameAsync(user, model.UserName);
        if (!setUserNameResult.Succeeded)
        {
            foreach (var error in setUserNameResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        var setEmailResult = await _userManager.SetEmailAsync(user, model.Email);
        if (!setEmailResult.Succeeded)
        {
            foreach (var error in setEmailResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        user.EmailConfirmed = true;
        await _userManager.UpdateAsync(user);

        // Refresh the sign-in cookie since UserName/claims may have changed.
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "تم تحديث بياناتك بنجاح.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel passwordModel)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        var profileModel = new ProfileViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email,
            Roles = (await _userManager.GetRolesAsync(user)).ToList()
        };

        // Validate only the password fields (ProfileViewModel isn't posted from this form).
        ModelState.Clear();
        if (!TryValidateModel(passwordModel))
            return View(nameof(Profile), profileModel);

        var result = await _userManager.ChangePasswordAsync(user, passwordModel.CurrentPassword, passwordModel.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(nameof(Profile), profileModel);
        }

        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "تم تغيير كلمة المرور بنجاح.";
        return RedirectToAction(nameof(Profile));
    }

    private IActionResult LocalRedirectOrHome(string? returnUrl)
        => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
}
