using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record ShiftDto(
    int Id,
    string CashierId,
    string CashierName,
    int CashBoxId,
    ShiftStatus Status,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    decimal OpeningCash,
    decimal ExpectedClosingCash,
    decimal? CountedClosingCash,
    decimal? Variance,
    string? OpeningNotes,
    string? ClosingNotes);

/// <summary>Full reconciliation report for a single shift: cash math plus what was actually sold.</summary>
public record ShiftReportDto(
    ShiftDto Shift,
    int SalesCount,
    decimal SalesTotal,
    decimal CashCollected,
    int ReturnsCount,
    decimal ReturnsTotal,
    decimal ExpectedClosingCash);

public class OpenShiftDto
{
    public decimal OpeningCash { get; set; }
    public string? OpeningNotes { get; set; }
}

public class CloseShiftDto
{
    public int ShiftId { get; set; }
    public decimal CountedClosingCash { get; set; }
    public string? ClosingNotes { get; set; }
}
