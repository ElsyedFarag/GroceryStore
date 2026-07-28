using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// The four "advanced AI" analytics features layered on top of the basic Reports module:
/// seasonality-aware demand forecasting, smart pricing alerts, employee (cashier) performance
/// scoring, and market-basket (association) analysis. Everything is computed offline from the
/// store's own transactional data with statistics — no external AI/LLM call is required, so this
/// keeps working with no API key configured (unlike the free-text chat in IInventoryAssistantService).
/// </summary>
public interface ISmartAnalyticsService
{
    /// <summary>
    /// Forecasts demand per active product using historical daily sales, a day-of-week
    /// seasonality profile, and a recent-trend adjustment — not a flat "total ÷ days" average.
    /// </summary>
    Task<IReadOnlyList<DemandForecastRowDto>> GetDemandForecastAsync(CancellationToken ct = default);

    /// <summary>Single-product version of the above, e.g. for a product details page.</summary>
    Task<DemandForecastRowDto?> GetDemandForecastForProductAsync(int productId, CancellationToken ct = default);

    /// <summary>Flags products sold at a loss or with an unhealthily thin margin, with a suggested selling price.</summary>
    Task<IReadOnlyList<PricingAlertRowDto>> GetPricingAlertsAsync(CancellationToken ct = default);

    /// <summary>
    /// Per-cashier performance for the given date range: sales, shift-closing speed, cash
    /// variance and inventory-discrepancy involvement, combined into a comparable score.
    /// CashierName is left as the raw Id here (Application has no Identity access) — the
    /// controller resolves display names via UserManager, the same pattern IReportService uses.
    /// </summary>
    Task<IReadOnlyList<EmployeePerformanceRowDto>> GetEmployeePerformanceAsync(ReportDateRangeDto range, CancellationToken ct = default);

    /// <summary>
    /// Market basket analysis over approved sales invoices in the given range: which product
    /// pairs are bought together more often than chance would predict.
    /// </summary>
    /// <param name="minCoOccurrence">Minimum number of shared invoices for a pair to be reported (noise filter).</param>
    /// <param name="top">Maximum number of pairs to return, ranked by lift then co-occurrence.</param>
    Task<IReadOnlyList<ProductAffinityRowDto>> GetMarketBasketAnalysisAsync(
        ReportDateRangeDto range, int minCoOccurrence = 2, int top = 50, CancellationToken ct = default);

    /// <summary>
    /// True when an AI provider is configured and enabled in Settings (المساعد الذكي / AI tab) —
    /// lets the controller/view decide whether to bother asking for or showing an AI narrative.
    /// </summary>
    bool IsAiEnabled { get; }

    /// <summary>
    /// Sends the already-computed analytics (so the AI narrative is always consistent with what's
    /// on screen, and no data is recomputed) to the configured AI provider and asks it to write a
    /// short Arabic business summary with concrete, prioritized recommendations. Returns
    /// Result.Failure with a human-readable reason if AI is disabled/unconfigured or the call
    /// fails — callers should show the raw statistics regardless, this is a supplementary layer.
    /// </summary>
    Task<Result<string>> GetAiInsightsAsync(
        IReadOnlyList<DemandForecastRowDto> forecast,
        IReadOnlyList<PricingAlertRowDto> pricing,
        IReadOnlyList<EmployeePerformanceRowDto> employees,
        IReadOnlyList<ProductAffinityRowDto> basket,
        CancellationToken ct = default);

    /// <summary>
    /// Compares what each supplier has been charging for the same products, normalized to a
    /// price-per-base-unit so different pack sizes/units are still comparable, and automatically
    /// flags products where the supplier most recently bought from isn't the cheapest known
    /// option — with an estimate of what switching could have saved recently.
    /// </summary>
    /// <param name="lookbackDays">How far back to look at purchase history. Defaults to 180 days —
    /// long enough to catch infrequently-restocked products, recent enough that prices are still relevant.</param>
    Task<SupplierPriceComparisonResultDto> GetSupplierPriceComparisonAsync(int lookbackDays = 180, CancellationToken ct = default);
}
