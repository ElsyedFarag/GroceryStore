using System.ComponentModel.DataAnnotations;

namespace GroceryStore.Web.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "اسم المستخدم مطلوب")]
    [Display(Name = "اسم المستخدم أو البريد الإلكتروني")]
    public string UserNameOrEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور مطلوبة")]
    [DataType(DataType.Password)]
    [Display(Name = "كلمة المرور")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "تذكرني")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterUserViewModel
{
    [Required(ErrorMessage = "الاسم الكامل مطلوب")]
    [Display(Name = "الاسم الكامل")]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "اسم المستخدم")]
    public string UserName { get; set; } = string.Empty;

    [EmailAddress]
    [Display(Name = "البريد الإلكتروني")]
    public string? Email { get; set; }

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "كلمة المرور")]
    [MinLength(8, ErrorMessage = "يجب ألا تقل كلمة المرور عن 8 أحرف")]
    public string Password { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "كلمتا المرور غير متطابقتين")]
    [Display(Name = "تأكيد كلمة المرور")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "الدور مطلوب")]
    [Display(Name = "الدور الوظيفي")]
    public string Role { get; set; } = string.Empty;
}

/// <summary>
/// Self-service profile editing for the currently logged-in user.
/// Deliberately has NO Role property — role changes are an Admin-only action
/// (see UsersController), never something a user can do to their own account.
/// </summary>
public class ProfileViewModel
{
    public string Id { get; set; } = string.Empty;

    [Required(ErrorMessage = "الاسم الكامل مطلوب")]
    [Display(Name = "الاسم الكامل")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "اسم المستخدم مطلوب")]
    [Display(Name = "اسم المستخدم")]
    public string UserName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "صيغة البريد الإلكتروني غير صحيحة")]
    [Display(Name = "البريد الإلكتروني")]
    public string? Email { get; set; }

    /// <summary>Destination for WhatsApp 2FA codes (and any other WhatsApp messages to this staff member).</summary>
    [Display(Name = "رقم الواتساب")]
    public string? PhoneNumber { get; set; }

    /// <summary>Read-only — reflects ApplicationUser.TwoFactorEnabled. Changed only via the dedicated enable/disable actions, never through this form's Save.</summary>
    public bool TwoFactorEnabled { get; set; }

    /// <summary>Read-only, shown for context only (not editable here — Admin-only via UsersController).</summary>
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
}

/// <summary>Code-entry step of the WhatsApp two-factor sign-in flow (Account/LoginWith2fa).</summary>
public class LoginWith2faViewModel
{
    [Required(ErrorMessage = "كود التحقق مطلوب")]
    [Display(Name = "كود التحقق")]
    public string Code { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

/// <summary>Code-entry step of turning 2FA ON from the Profile page (Account/ConfirmEnableTwoFactor).</summary>
public class ConfirmEnableTwoFactorViewModel
{
    [Required(ErrorMessage = "كود التحقق مطلوب")]
    [Display(Name = "كود التحقق")]
    public string Code { get; set; } = string.Empty;
}

/// <summary>
/// Used only by the forced first-login password change screen (Account/ChangePasswordRequired).
/// No CurrentPassword field: the user already proved they know it by signing in, so re-asking
/// only adds friction without adding security here.
/// </summary>
public class ForceChangePasswordViewModel
{
    [Required(ErrorMessage = "كلمة المرور الجديدة مطلوبة")]
    [DataType(DataType.Password)]
    [MinLength(8, ErrorMessage = "يجب ألا تقل كلمة المرور عن 8 أحرف")]
    [Display(Name = "كلمة المرور الجديدة")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "تأكيد كلمة المرور مطلوب")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "كلمتا المرور غير متطابقتين")]
    [Display(Name = "تأكيد كلمة المرور الجديدة")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

/// <summary>Separate model for the password section of the profile page.</summary>
public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "كلمة المرور الحالية مطلوبة")]
    [DataType(DataType.Password)]
    [Display(Name = "كلمة المرور الحالية")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور الجديدة مطلوبة")]
    [DataType(DataType.Password)]
    [MinLength(8, ErrorMessage = "يجب ألا تقل كلمة المرور عن 8 أحرف")]
    [Display(Name = "كلمة المرور الجديدة")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "تأكيد كلمة المرور مطلوب")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "كلمتا المرور غير متطابقتين")]
    [Display(Name = "تأكيد كلمة المرور الجديدة")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
