using GroceryStore.Application.Interfaces;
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
    private readonly IWhatsAppService _whatsAppService;

    public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, IWhatsAppService whatsAppService)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _whatsAppService = whatsAppService;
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

        if (result.RequiresTwoFactor)
        {
            if (!_whatsAppService.IsEnabled)
            {
                // Safety valve: if the store's WhatsApp integration got disabled after this user
                // turned 2FA on, there'd be no way to ever deliver a code — fail loudly here
                // instead of silently stranding them at the login screen, and point at the fix
                // (an Admin can reset 2FA for this account from Users management).
                ModelState.AddModelError(string.Empty, "تكامل واتساب غير مفعّل حالياً، فلا يمكن إرسال كود التحقق. من فضلك تواصل مع المدير لإعادة ضبط التحقق بخطوتين لحسابك.");
                return View(model);
            }

            var code = await _userManager.GenerateTwoFactorTokenAsync(user, "Phone");
            await _whatsAppService.SendTextAsync(user.PhoneNumber!, $"كود الدخول إلى Rawaj: {code}\nصالح لمدة قصيرة، ولا تشاركه مع أحد.", HttpContext.RequestAborted);

            return RedirectToAction(nameof(LoginWith2fa), new { model.ReturnUrl, model.RememberMe });
        }

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "الحساب مقفل مؤقتاً بسبب محاولات دخول فاشلة متكررة.");
        else
            ModelState.AddModelError(string.Empty, "بيانات الدخول غير صحيحة.");

        return View(model);
    }

    // ---- WhatsApp two-factor sign-in (second step, only reached when the account has 2FA
    // enabled — see RequestEnableTwoFactor/ConfirmEnableTwoFactor below for how that's turned
    // on). Relies entirely on Identity's built-in two-factor cookie/flow: PasswordSignInAsync
    // above already recorded which user this is for us via GetTwoFactorAuthenticationUserAsync,
    // so nothing sensitive needs to travel through the URL/query string. ----

    [HttpGet]
    public async Task<IActionResult> LoginWith2fa(string? returnUrl = null, bool rememberMe = false)
    {
        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return RedirectToAction(nameof(Login));

        return View(new LoginWith2faViewModel { ReturnUrl = returnUrl, RememberMe = rememberMe });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> LoginWith2fa(LoginWith2faViewModel model)
    {
        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return RedirectToAction(nameof(Login));

        if (!ModelState.IsValid) return View(model);

        var code = model.Code.Replace(" ", string.Empty);
        var result = await _signInManager.TwoFactorSignInAsync("Phone", code, model.RememberMe, rememberClient: false);

        if (result.Succeeded)
            return LocalRedirectOrHome(model.ReturnUrl);

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "الحساب مقفل مؤقتاً بسبب محاولات دخول فاشلة متكررة.");
        else
            ModelState.AddModelError(string.Empty, "كود التحقق غير صحيح أو منتهي الصلاحية.");

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResendTwoFactorCode(string? returnUrl = null, bool rememberMe = false)
    {
        var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return RedirectToAction(nameof(Login));

        if (_whatsAppService.IsEnabled && !string.IsNullOrWhiteSpace(user.PhoneNumber))
        {
            var code = await _userManager.GenerateTwoFactorTokenAsync(user, "Phone");
            await _whatsAppService.SendTextAsync(user.PhoneNumber, $"كود الدخول إلى Rawaj: {code}\nصالح لمدة قصيرة، ولا تشاركه مع أحد.", HttpContext.RequestAborted);
            TempData["Success"] = "تم إرسال كود جديد على واتساب.";
        }

        return RedirectToAction(nameof(LoginWith2fa), new { returnUrl, rememberMe });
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
            PhoneNumber = user.PhoneNumber,
            TwoFactorEnabled = user.TwoFactorEnabled,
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
        model.TwoFactorEnabled = user.TwoFactorEnabled;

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

        // SetPhoneNumberAsync resets PhoneNumberConfirmed to false whenever the number actually
        // changes. If 2FA was on, that would leave it "enabled" but pointing at an unverified
        // number — so turn 2FA off too in that case rather than risk a silent lockout at the
        // next login. RequestEnableTwoFactor below re-verifies (and re-enables) it properly.
        var phoneChanged = !string.Equals(user.PhoneNumber, model.PhoneNumber, StringComparison.Ordinal);
        await _userManager.SetPhoneNumberAsync(user, model.PhoneNumber);
        if (phoneChanged && user.TwoFactorEnabled)
        {
            user.TwoFactorEnabled = false;
            TempData["Warning"] = "تم تحديث رقم الواتساب، وتم إيقاف التحقق بخطوتين مؤقتاً — من فضلك فعّله من جديد بالأسفل للتأكد من الرقم.";
        }

        user.EmailConfirmed = true;
        await _userManager.UpdateAsync(user);

        // Refresh the sign-in cookie since UserName/claims may have changed.
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "تم تحديث بياناتك بنجاح.";
        return RedirectToAction(nameof(Profile));
    }

    // ---- Turning WhatsApp 2FA on/off from the Profile page. Enabling requires proving the
    // stored phone number actually works by receiving and entering a real code first — this is
    // what sets PhoneNumberConfirmed, which login-time 2FA implicitly relies on being accurate. ----

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestEnableTwoFactor()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        if (string.IsNullOrWhiteSpace(user.PhoneNumber))
        {
            TempData["Error"] = "من فضلك أدخل رقم الواتساب في بياناتك أولاً ثم احفظه، وبعدها فعّل التحقق بخطوتين.";
            return RedirectToAction(nameof(Profile));
        }

        if (!_whatsAppService.IsEnabled)
        {
            TempData["Error"] = "تكامل واتساب غير مفعّل حالياً في إعدادات البرنامج، فلا يمكن إرسال أكواد التحقق. تواصل مع المدير لتفعيله أولاً.";
            return RedirectToAction(nameof(Profile));
        }

        var code = await _userManager.GenerateTwoFactorTokenAsync(user, "Phone");
        var sendResult = await _whatsAppService.SendTextAsync(user.PhoneNumber, $"كود تفعيل التحقق بخطوتين: {code}", HttpContext.RequestAborted);

        if (!sendResult.Succeeded)
        {
            TempData["Error"] = $"تعذّر إرسال كود التحقق: {string.Join("؛ ", sendResult.Errors)}";
            return RedirectToAction(nameof(Profile));
        }

        return RedirectToAction(nameof(ConfirmEnableTwoFactor));
    }

    [Authorize]
    [HttpGet]
    public IActionResult ConfirmEnableTwoFactor() => View(new ConfirmEnableTwoFactorViewModel());

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ConfirmEnableTwoFactor(ConfirmEnableTwoFactorViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        if (!ModelState.IsValid) return View(model);

        var code = model.Code.Replace(" ", string.Empty);
        var isValid = await _userManager.VerifyTwoFactorTokenAsync(user, "Phone", code);
        if (!isValid)
        {
            ModelState.AddModelError(string.Empty, "كود التحقق غير صحيح أو منتهي الصلاحية.");
            return View(model);
        }

        user.PhoneNumberConfirmed = true;
        user.TwoFactorEnabled = true;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "تم تفعيل التحقق بخطوتين عبر واتساب بنجاح.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DisableTwoFactor()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        user.TwoFactorEnabled = false;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "تم إيقاف التحقق بخطوتين.";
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
