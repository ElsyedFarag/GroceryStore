using Microsoft.AspNetCore.Identity;

namespace GroceryStore.Persistence.Identity;

/// <summary>
/// Overrides Identity's built-in (English) error messages with Arabic ones, so validation
/// failures surfaced via IdentityResult.Errors (password rules, duplicate username/email, etc.)
/// read consistently with the rest of the Arabic UI instead of dropping into English mid-form.
/// </summary>
public class ArabicIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "حدث خطأ غير متوقع." };

    public override IdentityError ConcurrencyFailure() => new() { Code = nameof(ConcurrencyFailure), Description = "فشلت العملية بسبب تعارض في التحديث المتزامن، حاول مرة أخرى." };

    public override IdentityError PasswordMismatch() => new() { Code = nameof(PasswordMismatch), Description = "كلمة المرور غير صحيحة." };

    public override IdentityError InvalidToken() => new() { Code = nameof(InvalidToken), Description = "رمز غير صالح." };

    public override IdentityError RecoveryCodeRedemptionFailed() => new() { Code = nameof(RecoveryCodeRedemptionFailed), Description = "فشل استخدام رمز الاسترداد." };

    public override IdentityError LoginAlreadyAssociated() => new() { Code = nameof(LoginAlreadyAssociated), Description = "يوجد مستخدم مرتبط بهذا الحساب بالفعل." };

    public override IdentityError InvalidUserName(string? userName) => new() { Code = nameof(InvalidUserName), Description = $"اسم المستخدم '{userName}' غير صالح، يمكن أن يحتوي فقط على حروف وأرقام." };

    public override IdentityError InvalidEmail(string? email) => new() { Code = nameof(InvalidEmail), Description = $"البريد الإلكتروني '{email}' غير صالح." };

    public override IdentityError DuplicateUserName(string userName) => new() { Code = nameof(DuplicateUserName), Description = $"اسم المستخدم '{userName}' مستخدم بالفعل." };

    public override IdentityError DuplicateEmail(string email) => new() { Code = nameof(DuplicateEmail), Description = $"البريد الإلكتروني '{email}' مستخدم بالفعل." };

    public override IdentityError InvalidRoleName(string? role) => new() { Code = nameof(InvalidRoleName), Description = $"اسم الدور '{role}' غير صالح." };

    public override IdentityError DuplicateRoleName(string role) => new() { Code = nameof(DuplicateRoleName), Description = $"الدور '{role}' موجود بالفعل." };

    public override IdentityError UserAlreadyHasPassword() => new() { Code = nameof(UserAlreadyHasPassword), Description = "المستخدم لديه كلمة مرور بالفعل." };

    public override IdentityError UserLockoutNotEnabled() => new() { Code = nameof(UserLockoutNotEnabled), Description = "قفل الحساب غير مفعّل لهذا المستخدم." };

    public override IdentityError UserAlreadyInRole(string role) => new() { Code = nameof(UserAlreadyInRole), Description = $"المستخدم لديه الدور '{role}' بالفعل." };

    public override IdentityError UserNotInRole(string role) => new() { Code = nameof(UserNotInRole), Description = $"المستخدم ليس لديه الدور '{role}'." };

    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = $"كلمة المرور يجب ألا تقل عن {length} أحرف." };

    public override IdentityError PasswordRequiresNonAlphanumeric() => new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "كلمة المرور يجب أن تحتوي على رمز واحد على الأقل (مثل !@#$)." };

    public override IdentityError PasswordRequiresDigit() => new() { Code = nameof(PasswordRequiresDigit), Description = "كلمة المرور يجب أن تحتوي على رقم واحد على الأقل ('0'-'9')." };

    public override IdentityError PasswordRequiresLower() => new() { Code = nameof(PasswordRequiresLower), Description = "كلمة المرور يجب أن تحتوي على حرف إنجليزي صغير واحد على الأقل ('a'-'z')." };

    public override IdentityError PasswordRequiresUpper() => new() { Code = nameof(PasswordRequiresUpper), Description = "كلمة المرور يجب أن تحتوي على حرف إنجليزي كبير واحد على الأقل ('A'-'Z')." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"كلمة المرور يجب أن تحتوي على {uniqueChars} أحرف مختلفة على الأقل." };
}
