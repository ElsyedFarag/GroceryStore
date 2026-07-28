using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

public class SmartAnalyticsViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    public IReadOnlyList<DemandForecastRowDto> DemandForecast { get; set; } = Array.Empty<DemandForecastRowDto>();
    public IReadOnlyList<PricingAlertRowDto> PricingAlerts { get; set; } = Array.Empty<PricingAlertRowDto>();
    public IReadOnlyList<EmployeePerformanceRowDto> EmployeePerformance { get; set; } = Array.Empty<EmployeePerformanceRowDto>();
    public IReadOnlyList<ProductAffinityRowDto> MarketBasket { get; set; } = Array.Empty<ProductAffinityRowDto>();

    public bool AiEnabled { get; set; }
    public string? AiInsight { get; set; }
    public string? AiUnavailableReason { get; set; }

    public SupplierPriceComparisonResultDto SupplierComparison { get; set; } =
        new(Array.Empty<SupplierPriceComparisonRowDto>(), Array.Empty<SupplierSwitchOpportunityDto>());
}
