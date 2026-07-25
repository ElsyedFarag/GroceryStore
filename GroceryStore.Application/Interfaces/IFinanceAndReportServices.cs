using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

public interface ICashBoxService
{
    Task<CashBoxDto?> GetMainCashBoxAsync(CancellationToken ct = default);
    Task<Result<CashBoxDto>> OpenAsync(OpenCashBoxDto dto, CancellationToken ct = default);
    Task<Result> RecordManualTransactionAsync(RecordManualCashTransactionDto dto, string? createdByUserId, CancellationToken ct = default);
    Task<PagedResult<CashTransactionDto>> GetTransactionsAsync(PagedRequest request, DateTime? date = null, CancellationToken ct = default);
    Task<Result<DailyClosingResultDto>> CloseAsync(CloseCashBoxDto dto, CancellationToken ct = default);
}

public interface IShiftService
{
    /// <summary>The cashier's currently open shift, if any. Used to gate POS checkout and to resume the right session on page load.</summary>
    Task<ShiftDto?> GetOpenShiftForCashierAsync(string cashierId, CancellationToken ct = default);
    Task<Result<ShiftDto>> OpenAsync(string cashierId, OpenShiftDto dto, CancellationToken ct = default);
    Task<Result<ShiftReportDto>> CloseAsync(string cashierId, CloseShiftDto dto, CancellationToken ct = default);
    Task<ShiftReportDto?> GetReportAsync(int shiftId, CancellationToken ct = default);
    Task<IReadOnlyList<ShiftDto>> GetOpenShiftsAsync(CancellationToken ct = default);
    Task<PagedResult<ShiftDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
}

public interface IExpenseService
{
    Task<Result<ExpenseDto>> CreateAsync(CreateExpenseDto dto, CancellationToken ct = default);
    Task<Result> DeleteAsync(int id, CancellationToken ct = default);
    Task<PagedResult<ExpenseDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
}

public interface IReportService
{
    Task<IReadOnlyList<SalesReportRowDto>> GetDailySalesAsync(ReportDateRangeDto range, CancellationToken ct = default);
    Task<IReadOnlyList<SalesReportRowDto>> GetMonthlySalesAsync(int year, CancellationToken ct = default);
    Task<IReadOnlyList<SalesByProductRowDto>> GetSalesByProductAsync(ReportDateRangeDto range, CancellationToken ct = default);
    Task<IReadOnlyList<SalesByCustomerRowDto>> GetSalesByCustomerAsync(ReportDateRangeDto range, CancellationToken ct = default);

    /// <summary>Per-cashier invoice count/totals/averages/discounts for the range - see CashierPerformanceRowDto.</summary>
    Task<IReadOnlyList<CashierPerformanceRowDto>> GetCashierPerformanceAsync(ReportDateRangeDto range, CancellationToken ct = default);

    Task<IReadOnlyList<PurchasesBySupplierRowDto>> GetPurchasesBySupplierAsync(ReportDateRangeDto range, CancellationToken ct = default);
    Task<IReadOnlyList<PurchasesByDateRowDto>> GetPurchasesByDateAsync(ReportDateRangeDto range, CancellationToken ct = default);

    Task<IReadOnlyList<CurrentStockRowDto>> GetCurrentStockAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LowStockRowDto>> GetLowStockReportAsync(CancellationToken ct = default);
    Task<IReadOnlyList<InventoryMovementRowDto>> GetInventoryMovementAsync(ReportDateRangeDto range, int? productId = null, CancellationToken ct = default);

    Task<FinancialSummaryDto> GetFinancialSummaryAsync(ReportDateRangeDto range, CancellationToken ct = default);
}

/// <summary>
/// Sends admin alert emails (e.g. low-stock digests). Implemented in Infrastructure using SMTP;
/// IsEnabled is false whenever no SMTP host/recipients are configured, so callers can skip the
/// work of composing a message instead of having every call silently no-op.
/// </summary>
public interface IEmailService
{
    bool IsEnabled { get; }
    Task SendToAdminsAsync(string subject, string body, CancellationToken ct = default);
}

/// <summary>
/// Fetches messages the app owner (you, the seller) posted for this install from
/// GroceryStore.LicenseServer's /api/announcements endpoint. Implemented in Infrastructure
/// using the same ServerUrl/license key as ILicenseService. Should fail silently (empty list)
/// when offline or not licensed yet — this is a best-effort notice channel, not core functionality.
/// </summary>
public interface IOwnerAnnouncementFetcher
{
    Task<IReadOnlyList<OwnerAnnouncementDto>> FetchActiveAsync(CancellationToken ct = default);
}

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetAllAsync(CancellationToken ct = default);
    Task MarkAllAsReadAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetUnreadAsync(CancellationToken ct = default);
    Task MarkAsReadAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Owner-to-client messages (NotificationType.OwnerAnnouncement) only — kept out of
    /// GetAllAsync/GetUnreadAsync so they never appear mixed in with the regular system
    /// notifications (low stock, debts, expiry). Backs the dedicated Messages page/bell.
    /// </summary>
    Task<IReadOnlyList<NotificationDto>> GetMessagesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetUnreadMessagesAsync(CancellationToken ct = default);
    Task MarkAllMessagesAsReadAsync(CancellationToken ct = default);

    /// <summary>
    /// Scans for low-stock products, customers/suppliers over a debt threshold, and creates
    /// Notification rows for anything not already flagged. Intended to run on a schedule
    /// (see Infrastructure background job, next step) as well as after each sale/purchase.
    /// </summary>
    Task GenerateNotificationsAsync(CancellationToken ct = default);

    /// <summary>
    /// Turns owner announcements fetched from the license server (see IOwnerAnnouncementFetcher)
    /// into in-app Notification rows, skipping any announcement id already imported before
    /// (read or unread) so the same message never appears twice.
    /// </summary>
    Task ImportOwnerAnnouncementsAsync(IReadOnlyList<OwnerAnnouncementDto> announcements, CancellationToken ct = default);
}
