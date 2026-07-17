using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly IReportService _reportService;
    private readonly ICashBoxService _cashBoxService;
    private readonly INotificationService _notificationService;

    public HomeController(IReportService reportService, ICashBoxService cashBoxService, INotificationService notificationService)
    {
        _reportService = reportService;
        _cashBoxService = cashBoxService;
        _notificationService = notificationService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var today = DateTime.UtcNow.Date;
        var last7Days = new ReportDateRangeDto(today.AddDays(-6), today.AddDays(1).AddTicks(-1));

        var dailySales = await _reportService.GetDailySalesAsync(last7Days, ct);
        var todayRow = dailySales.FirstOrDefault(d => d.Date == today);

        var cashBox = await _cashBoxService.GetMainCashBoxAsync(ct);
        var lowStock = await _reportService.GetLowStockReportAsync(ct);
        var notifications = await _notificationService.GetUnreadAsync(ct);

        var model = new DashboardViewModel
        {
            TodaySales = todayRow?.TotalSales ?? 0,
            TodayInvoiceCount = todayRow?.InvoiceCount ?? 0,
            CashBoxBalance = cashBox?.CurrentBalance ?? 0,
            LowStockProducts = lowStock,
            Notifications = notifications,
            Last7DaysSales = dailySales
        };

        return View(model);
    }

    public IActionResult Error() => View();
}
