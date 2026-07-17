using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

public class DashboardViewModel
{
    public decimal TodaySales { get; set; }
    public int TodayInvoiceCount { get; set; }
    public decimal CashBoxBalance { get; set; }
    public IReadOnlyList<LowStockRowDto> LowStockProducts { get; set; } = Array.Empty<LowStockRowDto>();
    public IReadOnlyList<NotificationDto> Notifications { get; set; } = Array.Empty<NotificationDto>();
    public IReadOnlyList<SalesReportRowDto> Last7DaysSales { get; set; } = Array.Empty<SalesReportRowDto>();
}
