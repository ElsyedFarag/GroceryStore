using GroceryStore.Application.Common;
using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

public class SmartAnalyticsService : ISmartAnalyticsService
{
    // ---- Demand forecasting tuning ----
    /// <summary>How many days of sales history feed the forecast. 12 weeks is enough to see a weekday/weekend pattern without going stale.</summary>
    private const int ForecastHistoryDays = 84;
    /// <summary>Clamp the trend adjustment so a short noisy spike/drop can't blow the forecast up or down unrealistically.</summary>
    private const decimal MaxTrendMagnitude = 0.75m; // ±75%

    // ---- Smart pricing tuning ----
    /// <summary>Below this margin %, a product is flagged as "thin margin" even though it's still profitable.</summary>
    private const decimal ThinMarginThresholdPercent = 10m;
    /// <summary>Default target margin % used to suggest a selling price when no better (category-based) reference is available.</summary>
    private const decimal DefaultTargetMarginPercent = 25m;

    private readonly IUnitOfWork _uow;
    private readonly IAiChatClient? _aiChatClient;

    public SmartAnalyticsService(IUnitOfWork uow, IAiChatClient? aiChatClient = null)
    {
        _uow = uow;
        _aiChatClient = aiChatClient;
    }

    public bool IsAiEnabled => _aiChatClient is { IsEnabled: true };

    // ===================================================================================
    // 1) Demand Forecasting
    // ===================================================================================

    public async Task<IReadOnlyList<DemandForecastRowDto>> GetDemandForecastAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query()
            .Include(p => p.Category)
            .Where(p => p.IsActive)
            .ToListAsync(ct);

        var salesByProductAndDay = await LoadDailySalesAsync(null, ct);

        var results = new List<DemandForecastRowDto>(products.Count);
        foreach (var product in products)
        {
            salesByProductAndDay.TryGetValue(product.Id, out var dailySales);
            results.Add(BuildForecast(product.Id, product.Name, product.Category?.Name ?? "-",
                product.CurrentStock, product.MinimumStock, dailySales));
        }

        // Products with no forecast-worthy signal (no stock issue projected, healthy stock) are
        // still useful to see in a full report, but the most actionable rows should surface first.
        return results
            .OrderByDescending(r => r.ForecastNext7Days > 0 && r.DaysUntilStockout.HasValue)
            .ThenBy(r => r.DaysUntilStockout ?? int.MaxValue)
            .ThenByDescending(r => r.ForecastNext30Days)
            .ToList();
    }

    public async Task<DemandForecastRowDto?> GetDemandForecastForProductAsync(int productId, CancellationToken ct = default)
    {
        var product = await _uow.Products.Query()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == productId, ct);
        if (product is null)
            return null;

        var salesByProductAndDay = await LoadDailySalesAsync(productId, ct);
        salesByProductAndDay.TryGetValue(productId, out var dailySales);

        return BuildForecast(product.Id, product.Name, product.Category?.Name ?? "-",
            product.CurrentStock, product.MinimumStock, dailySales);
    }

    /// <summary>Loads BaseQuantity sold per product per calendar day over the trailing ForecastHistoryDays window, from approved sales only.</summary>
    private async Task<Dictionary<int, Dictionary<DateTime, decimal>>> LoadDailySalesAsync(int? productId, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.Date.AddDays(-ForecastHistoryDays);

        var query = _uow.SalesInvoiceItems.Query()
            .Where(i => i.SalesInvoice.Status == InvoiceStatus.Approved && i.SalesInvoice.Date >= cutoff);
        if (productId.HasValue)
            query = query.Where(i => i.ProductId == productId.Value);

        var raw = await query
            .Select(i => new { i.ProductId, Date = i.SalesInvoice.Date.Date, Qty = i.Quantity * i.ConversionFactor })
            .ToListAsync(ct);

        var result = new Dictionary<int, Dictionary<DateTime, decimal>>();
        foreach (var row in raw)
        {
            if (!result.TryGetValue(row.ProductId, out var perDay))
                result[row.ProductId] = perDay = new Dictionary<DateTime, decimal>();

            perDay[row.Date] = perDay.TryGetValue(row.Date, out var existing) ? existing + row.Qty : row.Qty;
        }
        return result;
    }

    private static DemandForecastRowDto BuildForecast(
        int productId, string productName, string categoryName,
        decimal currentStock, decimal minimumStock,
        Dictionary<DateTime, decimal>? dailySales)
    {
        var today = DateTime.UtcNow.Date;
        var historyStart = today.AddDays(-ForecastHistoryDays);
        var daysWithData = dailySales?.Count(d => d.Key >= historyStart && d.Key < today) ?? 0;
        var totalSold = dailySales is null ? 0m : dailySales.Where(d => d.Key >= historyStart && d.Key < today).Sum(d => d.Value);

        var flatAvg = totalSold / ForecastHistoryDays;

        // --- Day-of-week seasonality: average sold on each weekday relative to the overall average. ---
        var weekdayFactors = new decimal[7];
        if (dailySales is not null && flatAvg > 0)
        {
            for (var dow = 0; dow < 7; dow++)
            {
                var daysOfThisWeekday = Enumerable.Range(0, ForecastHistoryDays)
                    .Select(offset => historyStart.AddDays(offset))
                    .Where(d => (int)d.DayOfWeek == dow)
                    .ToList();

                var soldOnThisWeekday = daysOfThisWeekday.Sum(d => dailySales.TryGetValue(d, out var q) ? q : 0m);
                var avgForWeekday = daysOfThisWeekday.Count > 0 ? soldOnThisWeekday / daysOfThisWeekday.Count : 0m;

                // Blend with the overall average (weight toward overall when history is thin) to avoid
                // wild factors from one or two data points, then convert to a multiplier vs the overall avg.
                var blended = daysWithData >= 21 ? avgForWeekday : (avgForWeekday + flatAvg) / 2;
                weekdayFactors[dow] = flatAvg > 0 ? blended / flatAvg : 1m;
            }
        }
        else
        {
            for (var dow = 0; dow < 7; dow++) weekdayFactors[dow] = 1m;
        }

        var seasonalAvg = flatAvg; // same central tendency, seasonality is applied per-day in the projection below

        // --- Trend: compare the more recent half of the window against the older half. ---
        var trendPercent = 0m;
        if (dailySales is not null && daysWithData >= 14)
        {
            var midpoint = historyStart.AddDays(ForecastHistoryDays / 2.0);
            var olderSum = dailySales.Where(d => d.Key >= historyStart && d.Key < midpoint).Sum(d => d.Value);
            var recentSum = dailySales.Where(d => d.Key >= midpoint && d.Key < today).Sum(d => d.Value);
            var halfDays = ForecastHistoryDays / 2m;
            var olderAvg = olderSum / halfDays;
            var recentAvg = recentSum / halfDays;

            if (olderAvg > 0)
                trendPercent = Math.Clamp((recentAvg - olderAvg) / olderAvg, -MaxTrendMagnitude, MaxTrendMagnitude);
            else if (recentAvg > 0)
                trendPercent = MaxTrendMagnitude; // went from nothing to something — treat as strong upward trend, capped
        }

        // --- Project forward day-by-day applying both the trend and that day's weekday factor. ---
        decimal ProjectDay(int offsetFromToday)
        {
            var date = today.AddDays(offsetFromToday);
            var factor = weekdayFactors[(int)date.DayOfWeek];
            return Math.Max(0, flatAvg * (1 + trendPercent) * factor);
        }

        var forecast7 = Math.Round(Enumerable.Range(0, 7).Sum(ProjectDay), 2);
        var forecast30 = Math.Round(Enumerable.Range(0, 30).Sum(ProjectDay), 2);

        var trendAdjustedDaily = forecast30 / 30m;
        int? daysUntilStockout = trendAdjustedDaily > 0 ? (int)Math.Floor(currentStock / trendAdjustedDaily) : null;

        string confidence = daysWithData >= 42 ? "مرتفعة" : daysWithData >= 14 ? "متوسطة" : "منخفضة";

        string recommendedAction;
        if (currentStock <= 0 && forecast7 > 0)
            recommendedAction = "نفاد المخزون — إعادة الطلب فورًا";
        else if (daysUntilStockout is <= 3)
            recommendedAction = $"الطلب خلال {Math.Max(daysUntilStockout.Value, 0)} يوم تقريبًا قبل النفاد";
        else if (daysUntilStockout is <= 14 || currentStock <= minimumStock)
            recommendedAction = "يُنصح بجدولة إعادة الطلب قريبًا";
        else if (trendPercent >= 0.2m)
            recommendedAction = "الطلب في ازدياد — راقب المخزون";
        else if (trendPercent <= -0.2m)
            recommendedAction = "الطلب في تراجع — تجنّب طلب كميات زائدة";
        else
            recommendedAction = "لا حاجة لإجراء حاليًا";

        return new DemandForecastRowDto(
            productId, productName, categoryName, currentStock, minimumStock,
            Math.Round(flatAvg, 3), Math.Round(seasonalAvg, 3),
            Math.Round(trendPercent * 100, 1),
            forecast7, forecast30, daysUntilStockout, confidence, recommendedAction);
    }

    // ===================================================================================
    // 2) Smart Pricing
    // ===================================================================================

    public async Task<IReadOnlyList<PricingAlertRowDto>> GetPricingAlertsAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query()
            .Include(p => p.Category)
            .Where(p => p.IsActive)
            .ToListAsync(ct);

        // A category-level reference margin (median of that category's healthy products) makes the
        // suggested price smarter than a single flat default — e.g. produce and canned goods
        // typically carry very different margins in real stores.
        var healthyMarginsByCategory = products
            .Where(p => p.PurchasePrice > 0 && p.SellingPrice > p.PurchasePrice)
            .GroupBy(p => p.CategoryId)
            .ToDictionary(g => g.Key, g => Median(g.Select(p => (p.SellingPrice - p.PurchasePrice) / p.PurchasePrice * 100m).ToList()));

        var results = new List<PricingAlertRowDto>(products.Count);
        foreach (var p in products)
        {
            var margin = p.SellingPrice - p.PurchasePrice;
            var marginPercent = p.PurchasePrice > 0
                ? margin / p.PurchasePrice * 100m
                : (margin > 0 ? 100m : 0m);

            PricingHealthStatus status;
            string message;
            if (margin < 0)
            {
                status = PricingHealthStatus.Loss;
                message = $"يُباع بخسارة {Math.Abs(margin):0.##} لكل وحدة (سعر البيع أقل من سعر الشراء).";
            }
            else if (marginPercent < ThinMarginThresholdPercent)
            {
                status = PricingHealthStatus.ThinMargin;
                message = $"هامش الربح ضعيف ({marginPercent:0.#}%) — أقل من الحد المستهدف {ThinMarginThresholdPercent:0.#}%.";
            }
            else
            {
                status = PricingHealthStatus.Healthy;
                message = $"هامش ربح جيد ({marginPercent:0.#}%).";
            }

            var targetMarginPercent = healthyMarginsByCategory.TryGetValue(p.CategoryId, out var catMedian) && catMedian > 0
                ? catMedian
                : DefaultTargetMarginPercent;
            var suggestedPrice = Math.Round(p.PurchasePrice * (1 + targetMarginPercent / 100m), 2);

            if (status != PricingHealthStatus.Healthy)
            {
                results.Add(new PricingAlertRowDto(
                    p.Id, p.Name, p.Category?.Name ?? "-",
                    p.PurchasePrice, p.SellingPrice, Math.Round(margin, 2), Math.Round(marginPercent, 1),
                    status, suggestedPrice, message));
            }
        }

        return results
            .OrderBy(r => r.Status) // Loss first, then ThinMargin
            .ThenBy(r => r.MarginPercent)
            .ToList();
    }

    private static decimal Median(List<decimal> values)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 0 ? (sorted[mid - 1] + sorted[mid]) / 2 : sorted[mid];
    }

    // ===================================================================================
    // 3) Employee (cashier) performance
    // ===================================================================================

    public async Task<IReadOnlyList<EmployeePerformanceRowDto>> GetEmployeePerformanceAsync(ReportDateRangeDto range, CancellationToken ct = default)
    {
        var invoices = await _uow.SalesInvoices.Query()
            .Where(s => s.Status == InvoiceStatus.Approved && s.CashierId != null && s.Date >= range.From && s.Date <= range.To)
            .Select(s => new { s.CashierId, s.TotalAmount, s.Discount })
            .ToListAsync(ct);

        var shifts = await _uow.Shifts.Query()
            .Where(s => s.Status == ShiftStatus.Closed && s.ClosedAt != null && s.OpenedAt >= range.From && s.OpenedAt <= range.To)
            .Select(s => new { s.Id, s.CashierId, s.OpenedAt, s.ClosedAt, s.CountedClosingCash, s.ExpectedClosingCash })
            .ToListAsync(ct);

        var shiftIds = shifts.Select(s => s.Id).ToList();
        var lastSaleByShift = await _uow.SalesInvoices.Query()
            .Where(s => s.ShiftId != null && shiftIds.Contains(s.ShiftId.Value) && s.Status == InvoiceStatus.Approved)
            .GroupBy(s => s.ShiftId!.Value)
            .Select(g => new { ShiftId = g.Key, LastSaleAt = g.Max(s => s.Date) })
            .ToDictionaryAsync(x => x.ShiftId, x => x.LastSaleAt, ct);

        var adjustments = await _uow.InventoryTransactions.Query()
            .Where(t => t.Type == InventoryTransactionType.Adjustment && t.CreatedBy != null
                        && t.Date >= range.From && t.Date <= range.To)
            .Select(t => new { t.CreatedBy, t.QuantityChange })
            .ToListAsync(ct);

        var cashierIds = invoices.Select(i => i.CashierId!)
            .Concat(shifts.Select(s => s.CashierId))
            .Concat(adjustments.Select(a => a.CreatedBy!))
            .Distinct()
            .ToList();

        var rows = new List<EmployeePerformanceRowDto>();
        foreach (var cashierId in cashierIds)
        {
            var cashierInvoices = invoices.Where(i => i.CashierId == cashierId).ToList();
            var cashierShifts = shifts.Where(s => s.CashierId == cashierId).ToList();
            var cashierAdjustments = adjustments.Where(a => a.CreatedBy == cashierId).ToList();

            decimal? avgDurationMinutes = cashierShifts.Count > 0
                ? Math.Round((decimal)cashierShifts.Average(s => (s.ClosedAt!.Value - s.OpenedAt).TotalMinutes), 1)
                : null;

            var closeDelays = cashierShifts
                .Where(s => lastSaleByShift.ContainsKey(s.Id))
                .Select(s => (decimal)(s.ClosedAt!.Value - lastSaleByShift[s.Id]).TotalMinutes)
                .Where(m => m >= 0)
                .ToList();
            decimal? avgCloseDelay = closeDelays.Count > 0 ? Math.Round(closeDelays.Average(), 1) : null;

            var variances = cashierShifts
                .Where(s => s.CountedClosingCash.HasValue)
                .Select(s => Math.Abs(s.CountedClosingCash!.Value - s.ExpectedClosingCash))
                .ToList();
            decimal? avgVariance = variances.Count > 0 ? Math.Round(variances.Average(), 2) : null;

            var invoiceCount = cashierInvoices.Count;
            var totalSales = cashierInvoices.Sum(i => i.TotalAmount);

            rows.Add(new EmployeePerformanceRowDto(
                cashierId,
                CashierName: cashierId, // resolved to a real display name by the controller via UserManager
                InvoiceCount: invoiceCount,
                TotalSales: totalSales,
                AverageInvoiceValue: invoiceCount > 0 ? Math.Round(totalSales / invoiceCount, 2) : 0,
                TotalDiscountGiven: cashierInvoices.Sum(i => i.Discount),
                ShiftsCount: cashierShifts.Count,
                AverageShiftDurationMinutes: avgDurationMinutes,
                AverageShiftCloseDelayMinutes: avgCloseDelay,
                AverageCashVariance: avgVariance,
                InventoryAdjustmentCount: cashierAdjustments.Count,
                InventoryAdjustmentAbsQuantity: cashierAdjustments.Sum(a => Math.Abs(a.QuantityChange)),
                PerformanceScore: 0)); // filled in below, once we know the group's min/max
        }

        return ScoreEmployeePerformance(rows);
    }

    /// <summary>
    /// Turns the raw per-cashier metrics into a comparable 0-100 score: higher sales is good,
    /// lower cash variance / fewer inventory discrepancies / faster shift closing is good. Uses
    /// min-max normalization within this group, so the score is only meaningful relative to the
    /// other cashiers in the same report run — it isn't a universal/absolute rating.
    /// </summary>
    private static List<EmployeePerformanceRowDto> ScoreEmployeePerformance(List<EmployeePerformanceRowDto> rows)
    {
        if (rows.Count == 0) return rows;

        decimal Normalize(decimal value, decimal min, decimal max, bool higherIsBetter)
        {
            if (max - min <= 0) return 50m; // no variation across the group — everyone is "average"
            var n = (value - min) / (max - min);
            return higherIsBetter ? n * 100m : (1 - n) * 100m;
        }

        var salesMin = rows.Min(r => r.TotalSales);
        var salesMax = rows.Max(r => r.TotalSales);
        var varianceMin = rows.Where(r => r.AverageCashVariance.HasValue).Select(r => r.AverageCashVariance!.Value).DefaultIfEmpty(0).Min();
        var varianceMax = rows.Where(r => r.AverageCashVariance.HasValue).Select(r => r.AverageCashVariance!.Value).DefaultIfEmpty(0).Max();
        var discMin = rows.Min(r => r.InventoryAdjustmentAbsQuantity);
        var discMax = rows.Max(r => r.InventoryAdjustmentAbsQuantity);
        var delayMin = rows.Where(r => r.AverageShiftCloseDelayMinutes.HasValue).Select(r => r.AverageShiftCloseDelayMinutes!.Value).DefaultIfEmpty(0).Min();
        var delayMax = rows.Where(r => r.AverageShiftCloseDelayMinutes.HasValue).Select(r => r.AverageShiftCloseDelayMinutes!.Value).DefaultIfEmpty(0).Max();

        var scored = new List<EmployeePerformanceRowDto>(rows.Count);
        foreach (var r in rows)
        {
            var salesScore = Normalize(r.TotalSales, salesMin, salesMax, higherIsBetter: true);
            var varianceScore = r.AverageCashVariance.HasValue ? Normalize(r.AverageCashVariance.Value, varianceMin, varianceMax, higherIsBetter: false) : 50m;
            var discrepancyScore = Normalize(r.InventoryAdjustmentAbsQuantity, discMin, discMax, higherIsBetter: false);
            var speedScore = r.AverageShiftCloseDelayMinutes.HasValue ? Normalize(r.AverageShiftCloseDelayMinutes.Value, delayMin, delayMax, higherIsBetter: false) : 50m;

            // Weighted composite: sales volume matters most, then cash accuracy, then closing speed and inventory accuracy.
            var score = Math.Round((salesScore * 0.4m) + (varianceScore * 0.25m) + (speedScore * 0.2m) + (discrepancyScore * 0.15m), 1);

            scored.Add(r with { PerformanceScore = score });
        }

        return scored.OrderByDescending(r => r.PerformanceScore).ToList();
    }

    // ===================================================================================
    // 4) Market Basket Analysis
    // ===================================================================================

    public async Task<IReadOnlyList<ProductAffinityRowDto>> GetMarketBasketAnalysisAsync(
        ReportDateRangeDto range, int minCoOccurrence = 2, int top = 50, CancellationToken ct = default)
    {
        var invoiceLines = await _uow.SalesInvoiceItems.Query()
            .Where(i => i.SalesInvoice.Status == InvoiceStatus.Approved
                        && i.SalesInvoice.Date >= range.From && i.SalesInvoice.Date <= range.To)
            .Select(i => new { i.SalesInvoiceId, i.ProductId, ProductName = i.Product.Name })
            .ToListAsync(ct);

        var productNames = new Dictionary<int, string>();
        var basketsByInvoice = new Dictionary<int, HashSet<int>>();
        foreach (var line in invoiceLines)
        {
            productNames[line.ProductId] = line.ProductName;
            if (!basketsByInvoice.TryGetValue(line.SalesInvoiceId, out var basket))
                basketsByInvoice[line.SalesInvoiceId] = basket = new HashSet<int>();
            basket.Add(line.ProductId);
        }

        var multiItemBaskets = basketsByInvoice.Values.Where(b => b.Count >= 2).ToList();
        var totalInvoices = basketsByInvoice.Count;
        if (totalInvoices == 0 || multiItemBaskets.Count == 0)
            return Array.Empty<ProductAffinityRowDto>();

        // How many invoices (of any size) contain each product — needed for confidence/lift.
        var productFrequency = new Dictionary<int, int>();
        foreach (var basket in basketsByInvoice.Values)
            foreach (var productId in basket)
                productFrequency[productId] = productFrequency.GetValueOrDefault(productId) + 1;

        var pairCounts = new Dictionary<(int A, int B), int>();
        foreach (var basket in multiItemBaskets)
        {
            var items = basket.OrderBy(id => id).ToList();
            for (var i = 0; i < items.Count; i++)
                for (var j = i + 1; j < items.Count; j++)
                {
                    var key = (items[i], items[j]);
                    pairCounts[key] = pairCounts.GetValueOrDefault(key) + 1;
                }
        }

        var results = new List<ProductAffinityRowDto>();
        foreach (var ((a, b), count) in pairCounts)
        {
            if (count < minCoOccurrence)
                continue;

            var support = (decimal)count / totalInvoices * 100m;
            var freqA = productFrequency[a];
            var freqB = productFrequency[b];

            // Report the direction with the higher confidence as the "primary" reading (A -> B),
            // since "if they buy A, they also buy B" is the more actionable phrasing for shelving/promos.
            var confAtoB = freqA > 0 ? (decimal)count / freqA * 100m : 0m;
            var confBtoA = freqB > 0 ? (decimal)count / freqB * 100m : 0m;
            var expectedBGivenChance = (decimal)freqB / totalInvoices * 100m;
            var lift = expectedBGivenChance > 0 ? Math.Round((confAtoB > confBtoA ? confAtoB : confBtoA) / expectedBGivenChance, 2) : 0m;

            var (fromId, fromName, toId, toName, confidence) = confAtoB >= confBtoA
                ? (a, productNames[a], b, productNames[b], confAtoB)
                : (b, productNames[b], a, productNames[a], confBtoA);

            results.Add(new ProductAffinityRowDto(
                fromId, fromName, toId, toName,
                count, Math.Round(support, 2), Math.Round(confidence, 1), lift));
        }

        return results
            .OrderByDescending(r => r.LiftScore)
            .ThenByDescending(r => r.CoOccurrenceCount)
            .Take(top)
            .ToList();
    }

    // ===================================================================================
    // AI narrative layer — takes the already-computed statistics above and asks the
    // configured AI provider (see IAiChatClient) to turn them into a short, prioritized,
    // human-readable summary. This is a thin, optional layer on top of real numbers: the AI
    // never invents data, it only reads and explains the same figures shown in the tables.
    // ===================================================================================

    public async Task<Result<string>> GetAiInsightsAsync(
        IReadOnlyList<DemandForecastRowDto> forecast,
        IReadOnlyList<PricingAlertRowDto> pricing,
        IReadOnlyList<EmployeePerformanceRowDto> employees,
        IReadOnlyList<ProductAffinityRowDto> basket,
        CancellationToken ct = default)
    {
        if (_aiChatClient is not { IsEnabled: true })
            return Result<string>.Failure("خاصية الذكاء الاصطناعي غير مفعّلة. يمكن تفعيلها من الإعدادات ← المساعد الذكي (AI).");

        var systemPrompt =
            "أنت محلل بيانات لمتجر بقالة. لديك أدناه نتائج جاهزة (محسوبة إحصائيًا وليست من تأليفك) عن: " +
            "توقّع الطلب، تنبيهات التسعير، أداء الموظفين، وتحليل سلة الشراء. مهمتك فقط تلخيص وترتيب أهم " +
            "النقاط وصياغة توصيات عملية قصيرة بالعربية — لا تخترع أرقامًا أو منتجات أو أسماء غير موجودة في " +
            "البيانات أدناه، ولا تكرر الجداول كاملة، وركّز على 4-6 نقاط الأكثر أهمية فقط. اجعل الرد نص عادي " +
            "مقسّم بعناوين قصيرة لكل محور (📦 المخزون، 💰 التسعير، 👥 الموظفون، 🛒 سلة الشراء) بدون Markdown معقد.\n\n" +
            BuildAiDataSnapshot(forecast, pricing, employees, basket);

        var result = await _aiChatClient.CompleteAsync(
            systemPrompt,
            "لخّص لي أهم النقاط والتوصيات العملية من هذه البيانات.",
            ct);

        return result.Succeeded && !string.IsNullOrWhiteSpace(result.Data)
            ? Result<string>.Success(result.Data!)
            : Result<string>.Failure(result.Errors.Length > 0 ? result.Errors : new[] { "تعذّر الحصول على رد من مزوّد الذكاء الاصطناعي." });
    }

    private static string BuildAiDataSnapshot(
        IReadOnlyList<DemandForecastRowDto> forecast,
        IReadOnlyList<PricingAlertRowDto> pricing,
        IReadOnlyList<EmployeePerformanceRowDto> employees,
        IReadOnlyList<ProductAffinityRowDto> basket)
    {
        var sb = new System.Text.StringBuilder();

        sb.AppendLine("== توقّع الطلب (أعلى مخاطر نفاد مخزون، حتى 10) ==");
        foreach (var r in forecast.Where(r => r.DaysUntilStockout.HasValue).OrderBy(r => r.DaysUntilStockout).Take(10))
            sb.AppendLine($"- {r.ProductName} ({r.CategoryName}): مخزون حالي {r.CurrentStock:0.##}، توقّع 7 أيام {r.ForecastNext7Days:0.##}، أيام حتى النفاد {r.DaysUntilStockout}، الاتجاه {r.TrendPercent:0.#}%، {r.RecommendedAction}");
        if (!forecast.Any(r => r.DaysUntilStockout.HasValue))
            sb.AppendLine("لا توجد منتجات مهددة بنفاد وشيك حاليًا.");

        sb.AppendLine();
        sb.AppendLine("== تنبيهات التسعير (حتى 10) ==");
        foreach (var r in pricing.Take(10))
            sb.AppendLine($"- {r.ProductName} ({r.CategoryName}): شراء {r.PurchasePrice:0.##} / بيع {r.SellingPrice:0.##}، الحالة: {(r.Status == PricingHealthStatus.Loss ? "بيع بخسارة" : "هامش ضعيف")}، السعر المقترح {r.SuggestedSellingPrice:0.##}");
        if (pricing.Count == 0)
            sb.AppendLine("لا توجد تنبيهات تسعير حاليًا.");

        sb.AppendLine();
        sb.AppendLine("== أداء الموظفين (حتى 10) ==");
        foreach (var r in employees.Take(10))
            sb.AppendLine($"- {r.CashierName}: مبيعات {r.TotalSales:0.##} عبر {r.InvoiceCount} فاتورة، متوسط تأخير إغلاق الشيفت {r.AverageShiftCloseDelayMinutes?.ToString("0.#") ?? "-"} دقيقة، فرق صندوق متوسط {r.AverageCashVariance?.ToString("0.##") ?? "-"}، تعديلات مخزون {r.InventoryAdjustmentCount}، تقييم {r.PerformanceScore:0.#}/100");
        if (employees.Count == 0)
            sb.AppendLine("لا توجد بيانات موظفين في الفترة المحددة.");

        sb.AppendLine();
        sb.AppendLine("== أهم روابط سلة الشراء (حتى 10) ==");
        foreach (var r in basket.Take(10))
            sb.AppendLine($"- {r.ProductAName} + {r.ProductBName}: {r.CoOccurrenceCount} فاتورة مشتركة، ثقة {r.ConfidencePercent:0.#}%، قوة ارتباط {r.LiftScore:0.##}x");
        if (basket.Count == 0)
            sb.AppendLine("لا توجد ارتباطات كافية بين المنتجات في الفترة المحددة.");

        return sb.ToString();
    }

    // ===================================================================================
    // 5) Supplier Price Comparison
    // ===================================================================================

    public async Task<SupplierPriceComparisonResultDto> GetSupplierPriceComparisonAsync(int lookbackDays = 180, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.Date.AddDays(-lookbackDays);

        var lines = await _uow.PurchaseInvoices.Query()
            .Where(p => p.Status == InvoiceStatus.Approved && p.Date >= cutoff)
            .SelectMany(p => p.Items, (p, i) => new
            {
                i.ProductId,
                ProductName = i.Product.Name,
                CategoryName = i.Product.Category.Name,
                p.SupplierId,
                SupplierName = p.Supplier.Name,
                Date = p.Date,
                // Normalize to price-per-base-unit so a supplier selling by the carton and another
                // selling by the piece for the same product are still directly comparable.
                UnitPrice = i.ConversionFactor > 0 ? i.UnitPrice / i.ConversionFactor : i.UnitPrice,
                i.BaseQuantity
            })
            .ToListAsync(ct);

        if (lines.Count == 0)
            return new SupplierPriceComparisonResultDto(Array.Empty<SupplierPriceComparisonRowDto>(), Array.Empty<SupplierSwitchOpportunityDto>());

        var preferredSupplierByProduct = await _uow.Products.Query()
            .Where(p => p.PreferredSupplierId != null)
            .Select(p => new { p.Id, p.PreferredSupplierId })
            .ToDictionaryAsync(p => p.Id, p => p.PreferredSupplierId!.Value, ct);

        // ---- Per (product, supplier) rows ----
        var grouped = lines
            .GroupBy(l => new { l.ProductId, l.ProductName, l.CategoryName, l.SupplierId, l.SupplierName })
            .Select(g =>
            {
                var last = g.OrderByDescending(l => l.Date).First();
                var weightedAvg = g.Sum(l => l.BaseQuantity) > 0
                    ? g.Sum(l => l.UnitPrice * l.BaseQuantity) / g.Sum(l => l.BaseQuantity)
                    : g.Average(l => l.UnitPrice);

                return new
                {
                    g.Key.ProductId,
                    g.Key.ProductName,
                    g.Key.CategoryName,
                    g.Key.SupplierId,
                    g.Key.SupplierName,
                    LastUnitPrice = last.UnitPrice,
                    LastPurchaseDate = last.Date,
                    PurchaseCount = g.Count(),
                    AverageUnitPrice = weightedAvg,
                    TotalQuantityPurchased = g.Sum(l => l.BaseQuantity)
                };
            })
            .ToList();

        var rows = new List<SupplierPriceComparisonRowDto>();
        var switchOpportunities = new List<SupplierSwitchOpportunityDto>();

        foreach (var byProduct in grouped.GroupBy(g => new { g.ProductId, g.ProductName, g.CategoryName }))
        {
            var suppliers = byProduct.ToList();
            if (suppliers.Count < 2)
            {
                // Nothing to *compare* with a single supplier — still record the row (useful
                // context elsewhere) but it can never be flagged as a switch opportunity.
                var only = suppliers[0];
                rows.Add(new SupplierPriceComparisonRowDto(
                    only.ProductId, only.ProductName, only.CategoryName, only.SupplierId, only.SupplierName,
                    Math.Round(only.LastUnitPrice, 3), only.LastPurchaseDate, only.PurchaseCount, Math.Round(only.AverageUnitPrice, 3),
                    only.TotalQuantityPurchased, IsCheapest: true,
                    IsPreferredSupplier: preferredSupplierByProduct.TryGetValue(only.ProductId, out var pid) && pid == only.SupplierId));
                continue;
            }

            var cheapest = suppliers.OrderBy(s => s.LastUnitPrice).First();
            var current = suppliers.OrderByDescending(s => s.LastPurchaseDate).First(); // whoever we bought it from most recently

            foreach (var s in suppliers.OrderBy(s => s.LastUnitPrice))
            {
                rows.Add(new SupplierPriceComparisonRowDto(
                    s.ProductId, s.ProductName, s.CategoryName, s.SupplierId, s.SupplierName,
                    Math.Round(s.LastUnitPrice, 3), s.LastPurchaseDate, s.PurchaseCount, Math.Round(s.AverageUnitPrice, 3),
                    s.TotalQuantityPurchased, IsCheapest: s.SupplierId == cheapest.SupplierId,
                    IsPreferredSupplier: preferredSupplierByProduct.TryGetValue(s.ProductId, out var pid2) && pid2 == s.SupplierId));
            }

            // Only worth flagging if the current supplier is meaningfully (not just rounding-noise) pricier.
            const decimal minSavingsPercentToFlag = 2m;
            if (current.SupplierId != cheapest.SupplierId && current.LastUnitPrice > cheapest.LastUnitPrice)
            {
                var unitSavings = current.LastUnitPrice - cheapest.LastUnitPrice;
                var savingsPercent = current.LastUnitPrice > 0 ? unitSavings / current.LastUnitPrice * 100m : 0m;
                if (savingsPercent >= minSavingsPercentToFlag)
                {
                    switchOpportunities.Add(new SupplierSwitchOpportunityDto(
                        current.ProductId, current.ProductName, current.CategoryName,
                        current.SupplierName, Math.Round(current.LastUnitPrice, 3),
                        cheapest.SupplierName, Math.Round(cheapest.LastUnitPrice, 3),
                        Math.Round(unitSavings, 3), Math.Round(savingsPercent, 1),
                        current.TotalQuantityPurchased,
                        Math.Round(unitSavings * current.TotalQuantityPurchased, 2)));
                }
            }
        }

        return new SupplierPriceComparisonResultDto(
            rows.OrderBy(r => r.ProductName).ThenBy(r => r.LastUnitPrice).ToList(),
            switchOpportunities.OrderByDescending(o => o.EstimatedRecentSavings).ToList());
    }
}
