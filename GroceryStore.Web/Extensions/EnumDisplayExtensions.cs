using GroceryStore.Domain.Enums;

namespace GroceryStore.Web.Extensions;

/// <summary>
/// Every enum rendered anywhere in the UI should go through one of these instead of relying on
/// the raw C# member name (e.g. "@inv.Status" prints "Approved", not "معتمدة"). Keeping the
/// mapping in one file makes it easy to spot anything still missing Arabic text.
/// </summary>
public static class EnumDisplayExtensions
{
    public static string ToArabicString(this InvoiceStatus status) => status switch
    {
        InvoiceStatus.Draft => "مسودة",
        InvoiceStatus.Approved => "معتمدة",
        InvoiceStatus.Cancelled => "ملغاة",
        _ => status.ToString()
    };

    public static string ToArabicString(this PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "نقدي",
        PaymentMethod.Credit => "آجل",
        PaymentMethod.Partial => "دفع جزئي",
        _ => method.ToString()
    };

    public static string ToArabicString(this InventoryTransactionType type) => type switch
    {
        InventoryTransactionType.Purchase => "شراء",
        InventoryTransactionType.Sale => "بيع",
        InventoryTransactionType.PurchaseReturn => "مرتجع شراء",
        InventoryTransactionType.SaleReturn => "مرتجع بيع",
        InventoryTransactionType.Adjustment => "تعديل يدوي",
        _ => type.ToString()
    };

    public static string ToArabicString(this CashTransactionType type) => type switch
    {
        CashTransactionType.Income => "إيداع (دخل)",
        CashTransactionType.Expense => "سحب (مصروف)",
        _ => type.ToString()
    };

    public static string ToArabicString(this CashTransactionSource source) => source switch
    {
        CashTransactionSource.Sale => "بيع",
        CashTransactionSource.Purchase => "شراء",
        CashTransactionSource.SaleReturn => "مرتجع بيع",
        CashTransactionSource.PurchaseReturn => "مرتجع شراء",
        CashTransactionSource.Expense => "مصروف",
        CashTransactionSource.SupplierPayment => "دفعة لمورد",
        CashTransactionSource.CustomerPayment => "دفعة من عميل",
        CashTransactionSource.OpeningBalance => "رصيد افتتاحي",
        CashTransactionSource.Manual => "حركة يدوية",
        _ => source.ToString()
    };

    public static string ToArabicString(this ExpenseCategoryType category) => category switch
    {
        ExpenseCategoryType.Rent => "إيجار",
        ExpenseCategoryType.Electricity => "كهرباء",
        ExpenseCategoryType.Salaries => "رواتب",
        ExpenseCategoryType.Transportation => "مواصلات",
        ExpenseCategoryType.Miscellaneous => "متنوع",
        _ => category.ToString()
    };

    public static string ToArabicString(this NotificationType type) => type switch
    {
        NotificationType.LowStock => "مخزون منخفض",
        NotificationType.CustomerDebt => "مديونية عميل",
        NotificationType.SupplierBalance => "رصيد مورد",
        NotificationType.NearExpiry => "قرب انتهاء الصلاحية",
        NotificationType.OwnerAnnouncement => "رسالة من الدعم الفني",
        NotificationType.BackupFailed => "فشل النسخ الاحتياطي",
        _ => type.ToString()
    };

    /// <summary>Translates an ASP.NET Identity role name (Admin/Cashier/StoreKeeper) to Arabic for display.</summary>
    public static string ToArabicRoleName(this string role) => role switch
    {
        GroceryStore.Persistence.Identity.Roles.Admin => "مدير",
        GroceryStore.Persistence.Identity.Roles.Cashier => "كاشير",
        GroceryStore.Persistence.Identity.Roles.StoreKeeper => "أمين مخزن",
        _ => role
    };
}
