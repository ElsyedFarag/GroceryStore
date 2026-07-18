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
    NearExpiry = 4
}

public enum ShiftStatus
{
    Open = 1,
    Closed = 2
}
