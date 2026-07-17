using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record CashBoxDto(int Id, string Name, decimal OpeningBalance, decimal CurrentBalance, DateTime? LastClosedAt);

public record CashTransactionDto(
    int Id,
    CashTransactionType Type,
    CashTransactionSource Source,
    decimal Amount,
    DateTime Date,
    string? ReferenceType,
    int? ReferenceId,
    string? Notes);

public class OpenCashBoxDto
{
    public decimal OpeningBalance { get; set; }
}

public class RecordManualCashTransactionDto
{
    public int CashBoxId { get; set; }
    public CashTransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Result of the "daily closing" action: expected vs actual counted cash, and the variance.</summary>
public record DailyClosingResultDto(DateTime ClosedAt, decimal OpeningBalance, decimal TotalIncome, decimal TotalExpense, decimal ExpectedBalance, decimal CountedBalance, decimal Variance);

public class CloseCashBoxDto
{
    public int CashBoxId { get; set; }
    public decimal CountedBalance { get; set; }
}

public record ExpenseDto(int Id, ExpenseCategoryType Category, decimal Amount, DateTime Date, string? Notes);

public class CreateExpenseDto
{
    public ExpenseCategoryType Category { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}
