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
    private readonly IReportExportService _reportExportService;
    private readonly IAppSettingsService _settingsService;

    public ReportsController(IReportService reportService, IReportExportService reportExportService, IAppSettingsService settingsService)
    {
        _reportService = reportService;
        _reportExportService = reportExportService;
        _settingsService = settingsService;
    }

    public async Task<IActionResult> Index(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var model = await BuildViewModelAsync(from, to, ct);
        return View(model);
    }

    public async Task<IActionResult> ExportPdf(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var model = await BuildViewModelAsync(from, to, ct);
        var bytes = _reportExportService.ExportToPdf(await ToExportDtoAsync(model, ct));
        var fileName = $"تقرير_{model.From:yyyyMMdd}_{model.To:yyyyMMdd}.pdf";
        return File(bytes, "application/pdf", fileName);
    }

    public async Task<IActionResult> ExportExcel(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var model = await BuildViewModelAsync(from, to, ct);
        var bytes = _reportExportService.ExportToExcel(await ToExportDtoAsync(model, ct));
        var fileName = $"تقرير_{model.From:yyyyMMdd}_{model.To:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private async Task<ReportsViewModel> BuildViewModelAsync(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = new ReportDateRangeDto(
            from ?? DateTime.UtcNow.Date.AddDays(-30),
            to ?? DateTime.UtcNow.Date.AddDays(1).AddTicks(-1));

        return new ReportsViewModel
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
    }

    private async Task<ReportsExportDto> ToExportDtoAsync(ReportsViewModel m, CancellationToken ct)
    {
        var storeName = (await _settingsService.GetAsync(ct)).StoreName;

        return new ReportsExportDto(
            storeName, m.From, m.To, m.DailySales, m.SalesByProduct, m.SalesByCustomer,
            m.PurchasesBySupplier, m.PurchasesByDate, m.CurrentStock, m.LowStock, m.FinancialSummary);
    }
}
