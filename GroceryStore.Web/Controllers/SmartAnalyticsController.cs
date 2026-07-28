using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Persistence.Identity;
using GroceryStore.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Web.Controllers;

/// <summary>
/// The "advanced analytics" features: demand forecasting (seasonality-aware), smart pricing
/// alerts, employee performance scoring, market basket analysis, and automatic supplier price
/// comparison. Sits alongside the basic Reports module and shares its permission, since it's
/// really just a smarter report set.
/// </summary>
[Authorize(Policy = Permissions.Reports)]
public class SmartAnalyticsController : Controller
{
    private readonly ISmartAnalyticsService _analyticsService;
    private readonly UserManager<ApplicationUser> _userManager;

    public SmartAnalyticsController(ISmartAnalyticsService analyticsService, UserManager<ApplicationUser> userManager)
    {
        _analyticsService = analyticsService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = new ReportDateRangeDto(
            from ?? DateTime.UtcNow.Date.AddDays(-30),
            to ?? DateTime.UtcNow.Date.AddDays(1).AddTicks(-1));

        var employeePerformance = await _analyticsService.GetEmployeePerformanceAsync(range, ct);
        var employeePerformanceWithNames = new List<EmployeePerformanceRowDto>(employeePerformance.Count);
        foreach (var row in employeePerformance)
        {
            var user = await _userManager.FindByIdAsync(row.CashierId);
            employeePerformanceWithNames.Add(row with { CashierName = user?.FullName ?? row.CashierId });
        }

        var demandForecast = await _analyticsService.GetDemandForecastAsync(ct);
        var pricingAlerts = await _analyticsService.GetPricingAlertsAsync(ct);
        var marketBasket = await _analyticsService.GetMarketBasketAnalysisAsync(range, ct: ct);
        var supplierComparison = await _analyticsService.GetSupplierPriceComparisonAsync(ct: ct);

        string? aiInsight = null;
        string? aiUnavailableReason = null;
        if (_analyticsService.IsAiEnabled)
        {
            var aiResult = await _analyticsService.GetAiInsightsAsync(
                demandForecast, pricingAlerts, employeePerformanceWithNames, marketBasket, ct);
            if (aiResult.Succeeded)
                aiInsight = aiResult.Data;
            else
                aiUnavailableReason = string.Join(" ", aiResult.Errors);
        }

        var model = new SmartAnalyticsViewModel
        {
            From = range.From,
            To = range.To,
            DemandForecast = demandForecast,
            PricingAlerts = pricingAlerts,
            EmployeePerformance = employeePerformanceWithNames,
            MarketBasket = marketBasket,
            SupplierComparison = supplierComparison,
            AiInsight = aiInsight,
            AiEnabled = _analyticsService.IsAiEnabled,
            AiUnavailableReason = aiUnavailableReason
        };

        return View(model);
    }
}
