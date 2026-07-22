namespace GroceryStore.Domain.Enums;

public enum PaymentMethod
{
    Cash = 1,
    Credit = 2,
    Partial = 3
}

public enum InvoiceStatus
{
    Draft = 1,
    Approved = 2,
    Cancelled = 3
}

public enum InventoryTransactionType
{
    Purchase = 1,
    Sale = 2,
    PurchaseReturn = 3,
    SaleReturn = 4,
    Adjustment = 5
}

public enum CashTransactionType
{
    Income = 1,
    Expense = 2
}

public enum CashTransactionSource
{
    Sale = 1,
    Purchase = 2,
    SaleReturn = 3,
    PurchaseReturn = 4,
    Expense = 5,
    SupplierPayment = 6,
    CustomerPayment = 7,
    OpeningBalance = 8,
    Manual = 9
}

public enum ExpenseCategoryType
{
    Rent = 1,
    Electricity = 2,
    Salaries = 3,
    Transportation = 4,
    Miscellaneous = 5
}

public enum NotificationType
{
    LowStock = 1,
    CustomerDebt = 2,
    SupplierBalance = 3,
    NearExpiry = 4,
    OwnerAnnouncement = 5,
    BackupFailed = 6
}

public enum ShiftStatus
{
    Open = 1,
    Closed = 2
}

/// <summary>How a scheduled ProductDiscount's Value is interpreted.</summary>
public enum DiscountType
{
    Percentage = 1,
    FixedAmount = 2
}

/// <summary>The kind of change an AuditLog entry records.</summary>
public enum AuditAction
{
    Created = 1,
    Updated = 2,
    Deleted = 3
}

/// <summary>The kind of notification an OutboxMessage is retrying.</summary>
public enum OutboxMessageType
{
    WhatsAppInvoice = 1
}

public enum OutboxStatus
{
    Pending = 1,
    Sent = 2,
    Abandoned = 3
}
