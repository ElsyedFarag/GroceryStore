using GroceryStore.Persistence.Identity;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

[Authorize(Policy = Permissions.Reports)]
public class ReportsController : Controller
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    public async Task<IActionResult> Index(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = new ReportDateRangeDto(
            from ?? DateTime.UtcNow.Date.AddDays(-30),
            to ?? DateTime.UtcNow.Date.AddDays(1).AddTicks(-1));

        var model = new ReportsViewModel
        {
            From = range.From,
            To = range.To,
            DailySales = await _reportService.GetDailySalesAsync(range, ct),
            SalesByProduct = await _reportService.GetSalesByProductAsync(range, ct),
            SalesByCustomer = await _reportService.GetSalesByCustomerAsync(range, ct),
            PurchasesBySupplier = await _reportService.GetPurchasesBySupplierAsync(range, ct),
            PurchasesByDate = await _reportService.GetPurchasesByDateAsync(range, ct),
            CurrentStock = await _reportService.GetCurrentStockAsync(ct),
            LowStock = await _reportService.GetLowStockReportAsync(ct),
            FinancialSummary = await _reportService.GetFinancialSummaryAsync(range, ct)
        };

        return View(model);
    }
}
