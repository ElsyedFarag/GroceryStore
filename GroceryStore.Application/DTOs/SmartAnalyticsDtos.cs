namespace GroceryStore.Application.DTOs;

// ===================================================================================
// 1) Demand Forecasting — historical + day-of-week seasonality + recent trend,
//    not a flat "total / days" average.
// ===================================================================================

/// <summary>
/// Forecasted demand for one product, built from its own sales history (see
/// ISmartAnalyticsService.GetDemandForecastAsync for the algorithm). Everything here is computed
/// from real transactions — no external AI call is involved, so this always works offline.
/// </summary>
public record DemandForecastRowDto(
    int ProductId,
    string ProductName,
    string CategoryName,
    decimal CurrentStock,
    decimal MinimumStock,
    /// <summary>Plain historical daily average over the lookback window — kept for comparison with the seasonality-adjusted figure below.</summary>
    decimal FlatAvgDailySales,
    /// <summary>Baseline daily sales after applying this product's day-of-week seasonality profile (e.g. weekends vs weekdays).</summary>
    decimal SeasonalAvgDailySales,
    /// <summary>% change between the recent half and the older half of the lookback window. Positive = demand accelerating, negative = slowing down.</summary>
    decimal TrendPercent,
    decimal ForecastNext7Days,
    decimal ForecastNext30Days,
    int? DaysUntilStockout,
    string Confidence, // "مرتفعة" / "متوسطة" / "منخفضة" — based on how much history is available
    string RecommendedAction);

// ===================================================================================
// 2) Smart Pricing — margin health check + alerts + a suggested selling price.
// ===================================================================================

public enum PricingHealthStatus
{
    Loss = 1,       // selling below cost
    ThinMargin = 2, // positive but unhealthily low margin
    Healthy = 3
}

public record PricingAlertRowDto(
    int ProductId,
    string ProductName,
    string CategoryName,
    decimal PurchasePrice,
    decimal SellingPrice,
    decimal MarginAmount,
    decimal MarginPercent,
    PricingHealthStatus Status,
    decimal SuggestedSellingPrice,
    string Message);

// ===================================================================================
// 3) Employee ("Cashier") Performance — sales + shift-closing speed + cash & inventory
//    discrepancies, combined into one comparable score.
// ===================================================================================

public record EmployeePerformanceRowDto(
    string CashierId,
    string CashierName,
    int InvoiceCount,
    decimal TotalSales,
    decimal AverageInvoiceValue,
    decimal TotalDiscountGiven,
    int ShiftsCount,
    /// <summary>Average time (minutes) the cashier's shifts stayed open.</summary>
    decimal? AverageShiftDurationMinutes,
    /// <summary>Average time (minutes) between the shift's last sale and the moment it was closed — a proxy for "how quickly they close out at the end of the day".</summary>
    decimal? AverageShiftCloseDelayMinutes,
    /// <summary>Average absolute cash drawer variance (counted − expected) across their closed shifts.</summary>
    decimal? AverageCashVariance,
    /// <summary>Manual stock adjustments recorded under this user during the period — a proxy for inventory-count discrepancies they were involved in.</summary>
    int InventoryAdjustmentCount,
    decimal InventoryAdjustmentAbsQuantity,
    /// <summary>0-100 composite score, comparable only across cashiers in the same report run (min-max normalized against the rest of the group).</summary>
    decimal PerformanceScore);

// ===================================================================================
// 4) Market Basket Analysis — which products are bought together.
// ===================================================================================

public record ProductAffinityRowDto(
    int ProductAId,
    string ProductAName,
    int ProductBId,
    string ProductBName,
    /// <summary>Number of invoices containing both products.</summary>
    int CoOccurrenceCount,
    /// <summary>CoOccurrenceCount / total invoices in range, as a %.</summary>
    decimal SupportPercent,
    /// <summary>Of invoices containing A, the % that also contain B.</summary>
    decimal ConfidencePercent,
    /// <summary>&gt;1 means A and B sell together more than chance would predict (the classic "shelf them together / bundle them" signal); &lt;1 means the opposite.</summary>
    decimal LiftScore);

// ===================================================================================
// 5) Supplier Price Comparison — same product, different suppliers, automatically flagged.
// ===================================================================================

/// <summary>One supplier's pricing history for one product, normalized to price-per-base-unit so a
/// supplier selling by the carton and another selling by the piece are still comparable.</summary>
public record SupplierPriceComparisonRowDto(
    int ProductId,
    string ProductName,
    string CategoryName,
    int SupplierId,
    string SupplierName,
    decimal LastUnitPrice,
    DateTime LastPurchaseDate,
    int PurchaseCount,
    decimal AverageUnitPrice,
    decimal TotalQuantityPurchased,
    bool IsCheapest,
    bool IsPreferredSupplier);

/// <summary>A product where the supplier most recently bought from isn't the cheapest known
/// option for it — the actionable "you could be saving money" signal.</summary>
public record SupplierSwitchOpportunityDto(
    int ProductId,
    string ProductName,
    string CategoryName,
    string CurrentSupplierName,
    decimal CurrentUnitPrice,
    string CheapestSupplierName,
    decimal CheapestUnitPrice,
    decimal UnitSavings,
    decimal SavingsPercent,
    decimal RecentQuantityFromCurrentSupplier,
    decimal EstimatedRecentSavings);

public record SupplierPriceComparisonResultDto(
    IReadOnlyList<SupplierPriceComparisonRowDto> Rows,
    IReadOnlyList<SupplierSwitchOpportunityDto> SwitchOpportunities);
