using GroceryStore.Application.DTOs;
using GroceryStore.Application.Interfaces;
using GroceryStore.Domain.Entities;
using GroceryStore.Domain.Enums;
using GroceryStore.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GroceryStore.Application.Services;

/// <summary>
/// Implements the AI Inventory Assistant. Reorder suggestions and anomaly detection always run on
/// rules/basic statistics computed over the store's own data — that stays fully offline and needs
/// no API key. The free-text chat (AskAsync), however, can optionally be answered by an external
/// AI/LLM provider (OpenAI, Anthropic, or any OpenAI-compatible endpoint — see IAiChatClient /
/// AiOptions), grounded on a snapshot of the same store data so its answers stay factual. When the
/// AI connection is disabled in Settings, not configured, or fails for any reason, AskAsync falls
/// back to the original offline keyword-matching logic, so the assistant always keeps working.
/// </summary>
public class InventoryAssistantService : IInventoryAssistantService
{
    /// <summary>How many days of sales history to look at when estimating daily sales velocity.</summary>
    private const int SalesHistoryDays = 30;

    /// <summary>How many days of stock coverage a reorder suggestion aims to cover.</summary>
    private const int TargetCoverageDays = 14;

    /// <summary>How many days of adjustment history to scan for anomalies.</summary>
    private const int AnomalyHistoryDays = 90;

    private readonly IUnitOfWork _uow;
    private readonly IAiChatClient? _aiChatClient;

    public InventoryAssistantService(IUnitOfWork uow, IAiChatClient? aiChatClient = null)
    {
        _uow = uow;
        _aiChatClient = aiChatClient;
    }

    public async Task<AssistantDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query().Where(p => p.IsActive).ToListAsync(ct);
        var reorderSuggestions = await GetReorderSuggestionsAsync(ct);
        var anomalies = await GetAnomaliesAsync(ct);

        return new AssistantDashboardDto(
            LowStockCount: products.Count(p => p.IsLowStock),
            NearExpiryCount: products.Count(p => p.IsNearExpiry),
            ExpiredCount: products.Count(p => p.IsExpired),
            AnomalyCount: anomalies.Count,
            ReorderSuggestionsCount: reorderSuggestions.Count,
            TotalInventoryValue: products.Sum(p => p.CurrentStock * p.PurchasePrice),
            TopReorderSuggestions: reorderSuggestions.Take(5).ToList(),
            RecentAnomalies: anomalies.Take(5).ToList());
    }

    public async Task<IReadOnlyList<ReorderSuggestionDto>> GetReorderSuggestionsAsync(CancellationToken ct = default)
    {
        var products = await _uow.Products.Query()
            .Include(p => p.Category)
            .Include(p => p.PreferredSupplier)
            .Where(p => p.IsActive)
            .ToListAsync(ct);

        var cutoff = DateTime.UtcNow.AddDays(-SalesHistoryDays);

        // Aggregate quantity sold per product over the trailing window, from approved sales only.
        // Uses BaseQuantity (Quantity * ConversionFactor), not the raw entered Quantity, since a
        // line can be sold in a non-base unit (e.g. "2 cartons") while Product.CurrentStock — which
        // this is compared against below — is always tracked in the base unit.
        var salesByProduct = await _uow.SalesInvoiceItems.Query()
            .Where(i => i.SalesInvoice.Status == InvoiceStatus.Approved && i.SalesInvoice.Date >= cutoff)
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, TotalSold = g.Sum(i => i.Quantity * i.ConversionFactor) })
            .ToDictionaryAsync(x => x.ProductId, x => x.TotalSold, ct);

        var suggestions = new List<ReorderSuggestionDto>();

        foreach (var product in products)
        {
            var totalSold = salesByProduct.TryGetValue(product.Id, out var sold) ? sold : 0m;
            var avgDailySales = totalSold / SalesHistoryDays;
            int? daysUntilStockout = avgDailySales > 0 ? (int)Math.Floor(product.CurrentStock / avgDailySales) : null;

            var willStockOutSoon = daysUntilStockout.HasValue && daysUntilStockout.Value <= TargetCoverageDays;
            if (!product.IsLowStock && !willStockOutSoon)
                continue; // healthy stock and no near-term stockout projected — nothing to suggest

            decimal suggestedQty;
            if (avgDailySales > 0)
            {
                suggestedQty = Math.Ceiling((avgDailySales * TargetCoverageDays) - product.CurrentStock);
            }
            else
            {
                // No recent sales history at all: fall back to topping back up to twice the reorder point.
                suggestedQty = Math.Ceiling((product.MinimumStock * 2) - product.CurrentStock);
            }
            suggestedQty = Math.Max(suggestedQty, product.IsLowStock ? Math.Max(product.MinimumStock, 1) : 0);
            if (suggestedQty <= 0)
                continue;

            string urgency;
            if (product.CurrentStock <= 0 || (daysUntilStockout.HasValue && daysUntilStockout.Value <= 1))
                urgency = "حرج";
            else if ((daysUntilStockout.HasValue && daysUntilStockout.Value <= 3) || (product.IsLowStock && avgDailySales == 0))
                urgency = "عاجل";
            else if ((daysUntilStockout.HasValue && daysUntilStockout.Value <= 7) || product.IsLowStock)
                urgency = "متوسط";
            else
                urgency = "منخفض";

            suggestions.Add(new ReorderSuggestionDto(
                ProductId: product.Id,
                ProductName: product.Name,
                CategoryName: product.Category?.Name ?? "-",
                CurrentStock: product.CurrentStock,
                MinimumStock: product.MinimumStock,
                AvgDailySales: Math.Round(avgDailySales, 2),
                DaysUntilStockout: daysUntilStockout,
                SuggestedReorderQty: suggestedQty,
                SupplierName: product.PreferredSupplier?.Name,
                Urgency: urgency));
        }

        return suggestions
            .OrderBy(s => UrgencyRank(s.Urgency))
            .ThenBy(s => s.DaysUntilStockout ?? int.MaxValue)
            .ToList();
    }

    public async Task<IReadOnlyList<InventoryAnomalyDto>> GetAnomaliesAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-AnomalyHistoryDays);

        var adjustments = await _uow.InventoryTransactions.Query()
            .Include(t => t.Product)
            .Where(t => t.Type == InventoryTransactionType.Adjustment && t.Date >= cutoff)
            .OrderBy(t => t.Date)
            .ToListAsync(ct);

        var anomalies = new List<InventoryAnomalyDto>();
        var flaggedTransactionIds = new HashSet<int>();

        foreach (var group in adjustments.GroupBy(t => t.ProductId))
        {
            var productAdjustments = group.OrderBy(t => t.Date).ToList();
            var product = productAdjustments[0].Product;
            var magnitudes = productAdjustments.Select(t => (double)Math.Abs(t.QuantityChange)).ToArray();

            // Rule 1: statistical outlier — needs enough history to establish a "normal" pattern.
            if (magnitudes.Length >= 3)
            {
                var mean = magnitudes.Average();
                var variance = magnitudes.Sum(m => Math.Pow(m - mean, 2)) / magnitudes.Length;
                var stdDev = Math.Sqrt(variance);

                if (stdDev > 0)
                {
                    foreach (var t in productAdjustments)
                    {
                        var z = (Math.Abs((double)t.QuantityChange) - mean) / stdDev;
                        if (z >= 2 && flaggedTransactionIds.Add(t.Id))
                        {
                            var priorStock = t.StockBalanceAfter - t.QuantityChange;
                            var severity = priorStock != 0
                                ? Math.Min(100m, Math.Abs(t.QuantityChange / priorStock) * 100m)
                                : 100m;

                            anomalies.Add(new InventoryAnomalyDto(
                                ProductId: t.ProductId,
                                ProductName: product.Name,
                                Date: t.Date,
                                AnomalyType: "تعديل غير معتاد",
                                Description: $"تعديل مخزون بمقدار {t.QuantityChange:0.##} يخرج بشكل ملحوظ عن النمط المعتاد لهذا المنتج ({productAdjustments.Count} تعديلات سابقة).",
                                SeverityPercent: Math.Round(severity, 1)));
                        }
                    }
                }
            }

            // Rule 2: a single large adjustment relative to the stock level it was applied against —
            // catches products that don't yet have enough history for rule 1.
            foreach (var t in productAdjustments)
            {
                if (flaggedTransactionIds.Contains(t.Id))
                    continue;

                var priorStock = t.StockBalanceAfter - t.QuantityChange;
                if (priorStock <= 0)
                    continue;

                var ratio = Math.Abs(t.QuantityChange) / priorStock;
                if (ratio >= 0.25m && Math.Abs(t.QuantityChange) >= 5)
                {
                    flaggedTransactionIds.Add(t.Id);
                    var direction = t.QuantityChange < 0 ? "نقص كبير" : "زيادة كبيرة";
                    anomalies.Add(new InventoryAnomalyDto(
                        ProductId: t.ProductId,
                        ProductName: product.Name,
                        Date: t.Date,
                        AnomalyType: direction + " في تعديل واحد",
                        Description: $"تعديل واحد غيّر المخزون بنسبة {ratio * 100:0.#}% من الرصيد السابق ({priorStock:0.##} ← {t.StockBalanceAfter:0.##}).",
                        SeverityPercent: Math.Round(Math.Min(100m, ratio * 100m), 1)));
                }
            }

            // Rule 3: repeated negative adjustments for the same product in a short window — a pattern
            // more indicative of recurring loss/shrinkage than any single transaction.
            var recentCutoff = DateTime.UtcNow.AddDays(-30);
            var recentNegative = productAdjustments.Where(t => t.QuantityChange < 0 && t.Date >= recentCutoff).ToList();
            if (recentNegative.Count >= 3)
            {
                var totalLoss = recentNegative.Sum(t => t.QuantityChange);
                anomalies.Add(new InventoryAnomalyDto(
                    ProductId: product.Id,
                    ProductName: product.Name,
                    Date: recentNegative.Max(t => t.Date),
                    AnomalyType: "نمط فقد متكرر",
                    Description: $"{recentNegative.Count} عمليات خصم يدوي خلال آخر 30 يومًا بإجمالي {Math.Abs(totalLoss):0.##} وحدة — يستحق المراجعة كاحتمال فقد أو سرقة.",
                    SeverityPercent: Math.Min(100m, recentNegative.Count * 15m)));
            }
        }

        return anomalies.OrderByDescending(a => a.Date).ToList();
    }

    public async Task<AssistantChatResponseDto> AskAsync(string message, CancellationToken ct = default)
    {
        var text = (message ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return new AssistantChatResponseDto(
                "اكتب سؤالك عن المخزون، مثل: \"ما هو المخزون المنخفض؟\" أو \"ما هي مقترحات إعادة الطلب؟\".",
                "empty",
                Array.Empty<AssistantChatRowDto>());
        }

        if (_aiChatClient is { IsEnabled: true })
        {
            var aiReply = await TryAskAiAsync(text, ct);
            if (aiReply is not null)
                return aiReply;
            // Falls through to the offline rule-based logic below on any AI failure (disabled
            // mid-request, network error, provider error, etc.) so the user still gets an answer.
        }

        if (ContainsAny(text, "منخفض", "نقص", "قليل", "low stock", "shortage"))
            return await BuildLowStockReplyAsync(ct);

        if (ContainsAny(text, "اعادة الطلب", "إعادة الطلب", "اعد الطلب", "أعد الطلب", "reorder", "اطلب", "أطلب"))
            return await BuildReorderReplyAsync(ct);

        if (ContainsAny(text, "شذوذ", "غريب", "خسارة", "فقد", "سرقة", "anomaly", "loss", "shrink"))
            return await BuildAnomalyReplyAsync(ct);

        if (ContainsAny(text, "انتهاء", "صلاحية", "منتهي", "expiry", "expire"))
            return await BuildExpiryReplyAsync(ct);

        if (ContainsAny(text, "قيمة المخزون", "قيمة", "قيمه", "value", "worth"))
            return await BuildValueReplyAsync(ct);

        if (ContainsAny(text, "مساعدة", "ماذا تفعل", "help", "capabilities", "مالذي تفعله"))
            return BuildHelpReply();

        var productReply = await TryBuildProductLookupReplyAsync(text, ct);
        if (productReply is not null)
            return productReply;

        return BuildHelpReply("لم أفهم السؤال تمامًا. جرّب صياغة أخرى، أو اسأل عن اسم منتج محدد.");
    }

    private async Task<AssistantChatResponseDto> BuildLowStockReplyAsync(CancellationToken ct)
    {
        var lowStock = (await _uow.Products.Query().Include(p => p.Category)
                .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
                .OrderBy(p => p.Name)
                .ToListAsync(ct));

        if (lowStock.Count == 0)
            return new AssistantChatResponseDto("لا توجد منتجات دون الحد الأدنى للمخزون حاليًا. 👍", "low_stock", Array.Empty<AssistantChatRowDto>());

        var rows = lowStock.Take(10)
            .Select(p => new AssistantChatRowDto(p.Name, $"الحد الأدنى: {p.MinimumStock:0.##}", $"{p.CurrentStock:0.##}"))
            .ToList();

        return new AssistantChatResponseDto($"يوجد {lowStock.Count} منتج دون الحد الأدنى للمخزون. أبرزها:", "low_stock", rows);
    }

    private async Task<AssistantChatResponseDto> BuildReorderReplyAsync(CancellationToken ct)
    {
        var suggestions = await GetReorderSuggestionsAsync(ct);
        if (suggestions.Count == 0)
            return new AssistantChatResponseDto("لا توجد مقترحات إعادة طلب حاليًا — مستويات المخزون تبدو كافية.", "reorder", Array.Empty<AssistantChatRowDto>());

        var rows = suggestions.Take(10)
            .Select(s => new AssistantChatRowDto(s.ProductName, $"الأولوية: {s.Urgency}", $"اطلب {s.SuggestedReorderQty:0.##}"))
            .ToList();

        return new AssistantChatResponseDto($"يوجد {suggestions.Count} منتج يُنصح بإعادة طلبه قريبًا:", "reorder", rows);
    }

    private async Task<AssistantChatResponseDto> BuildAnomalyReplyAsync(CancellationToken ct)
    {
        var anomalies = await GetAnomaliesAsync(ct);
        if (anomalies.Count == 0)
            return new AssistantChatResponseDto("لم يتم رصد أي حركات مخزون غير معتادة خلال آخر 90 يومًا.", "anomaly", Array.Empty<AssistantChatRowDto>());

        var rows = anomalies.Take(10)
            .Select(a => new AssistantChatRowDto(a.ProductName, a.AnomalyType, $"{a.SeverityPercent:0.#}%"))
            .ToList();

        return new AssistantChatResponseDto($"تم رصد {anomalies.Count} حالة تستحق المراجعة:", "anomaly", rows);
    }

    private async Task<AssistantChatResponseDto> BuildExpiryReplyAsync(CancellationToken ct)
    {
        var products = await _uow.Products.Query()
            .Where(p => p.IsActive && p.ExpiryDate != null)
            .ToListAsync(ct);

        var relevant = products.Where(p => p.IsExpired || p.IsNearExpiry)
            .OrderBy(p => p.ExpiryDate)
            .ToList();

        if (relevant.Count == 0)
            return new AssistantChatResponseDto("لا توجد منتجات منتهية أو قريبة من انتهاء الصلاحية حاليًا.", "expiry", Array.Empty<AssistantChatRowDto>());

        var rows = relevant.Take(10)
            .Select(p => new AssistantChatRowDto(p.Name, p.IsExpired ? "منتهي الصلاحية" : "قريب من الانتهاء", p.ExpiryDate!.Value.ToString("yyyy-MM-dd")))
            .ToList();

        return new AssistantChatResponseDto($"يوجد {relevant.Count} منتج منتهي أو قريب من الانتهاء:", "expiry", rows);
    }

    private async Task<AssistantChatResponseDto> BuildValueReplyAsync(CancellationToken ct)
    {
        var products = await _uow.Products.Query().Where(p => p.IsActive).ToListAsync(ct);
        var total = products.Sum(p => p.CurrentStock * p.PurchasePrice);

        return new AssistantChatResponseDto(
            $"القيمة التقديرية الحالية للمخزون (بسعر الشراء) هي {total:0.##}، عبر {products.Count} منتج نشط.",
            "value",
            Array.Empty<AssistantChatRowDto>());
    }

    private async Task<AssistantChatResponseDto?> TryBuildProductLookupReplyAsync(string text, CancellationToken ct)
    {
        // Only bother querying the DB if the message contains at least a few letters (avoids matching on
        // stray punctuation and keeps this cheap for obviously non-lookup messages).
        if (text.Length < 2)
            return null;

        var matches = await _uow.Products.Query()
            .Include(p => p.Category)
            .Where(p => p.IsActive && (text.Contains(p.Name) || (p.Barcode.Length >= 2 && text.Contains(p.Barcode))))
            .Take(5)
            .ToListAsync(ct);

        if (matches.Count == 0)
            return null;

        var rows = matches.Select(p => new AssistantChatRowDto(p.Name, p.Category?.Name ?? "-", $"{p.CurrentStock:0.##}")).ToList();
        return new AssistantChatResponseDto("وجدت هذه المنتجات المطابقة:", "product_lookup", rows);
    }

    /// <summary>
    /// Answers a free-text question via the external AI provider, grounded on a snapshot of the
    /// store's current inventory data (built the same way the offline replies above are, so the
    /// numbers are always consistent between the two modes). Returns null on any failure so the
    /// caller falls back to the offline logic instead of showing an error for what should be a
    /// transparent degrade.
    /// </summary>
    private async Task<AssistantChatResponseDto?> TryAskAiAsync(string text, CancellationToken ct)
    {
        if (_aiChatClient is null)
            return null;

        var systemPrompt = await BuildAiSystemPromptAsync(ct);
        var result = await _aiChatClient.CompleteAsync(systemPrompt, text, ct);

        return result.Succeeded && !string.IsNullOrWhiteSpace(result.Data)
            ? new AssistantChatResponseDto(result.Data!, "ai", Array.Empty<AssistantChatRowDto>())
            : null;
    }

    /// <summary>Builds the system prompt handed to the external AI provider: behaviour instructions
    /// plus a compact snapshot of the same data the offline rule-based replies are computed from.</summary>
    private async Task<string> BuildAiSystemPromptAsync(CancellationToken ct)
    {
        var dashboard = await GetDashboardAsync(ct);
        var reorderSuggestions = await GetReorderSuggestionsAsync(ct);
        var anomalies = await GetAnomaliesAsync(ct);

        var lowStockProducts = await _uow.Products.Query()
            .Where(p => p.IsActive && p.CurrentStock <= p.MinimumStock)
            .OrderBy(p => p.Name)
            .Select(p => new { p.Name, p.CurrentStock, p.MinimumStock })
            .Take(30)
            .ToListAsync(ct);

        var expiring = (await _uow.Products.Query()
                .Where(p => p.IsActive && p.ExpiryDate != null)
                .Select(p => new { p.Name, p.ExpiryDate, p.IsExpired, p.IsNearExpiry })
                .ToListAsync(ct))
            .Where(p => p.IsExpired || p.IsNearExpiry)
            .OrderBy(p => p.ExpiryDate)
            .Take(30)
            .ToList();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("أنت \"المساعد الذكي للمخزون\" داخل نظام إدارة محل بقالة. مهمتك الإجابة عن أسئلة صاحب المحل");
        sb.AppendLine("أو موظفيه عن حالة المخزون بالاعتماد فقط على البيانات المرفقة أدناه (وهي أحدث بيانات حقيقية من قاعدة البيانات).");
        sb.AppendLine("التزم بما يلي:");
        sb.AppendLine("- أجب دائمًا باللغة العربية، بإيجاز ووضوح، وبنبرة عملية مباشرة.");
        sb.AppendLine("- استخدم فقط الأرقام والأسماء الموجودة في البيانات أدناه؛ لا تختلق منتجات أو أرقامًا غير موجودة.");
        sb.AppendLine("- إن لم تكفِ البيانات المرفقة للإجابة، وضّح ذلك واقترح أين يمكن للمستخدم إيجاد التفاصيل داخل النظام (صفحات المخزون/المنتجات/التقارير).");
        sb.AppendLine("- لا تقدّم نصائح طبية أو قانونية أو مالية خارج نطاق إدارة المخزون.");
        sb.AppendLine();
        sb.AppendLine("=== ملخص لوحة المتابعة ===");
        sb.AppendLine($"عدد المنتجات دون الحد الأدنى: {dashboard.LowStockCount}");
        sb.AppendLine($"عدد المنتجات القريبة من انتهاء الصلاحية: {dashboard.NearExpiryCount}");
        sb.AppendLine($"عدد المنتجات منتهية الصلاحية: {dashboard.ExpiredCount}");
        sb.AppendLine($"عدد الحركات غير المعتادة (آخر {AnomalyHistoryDays} يومًا): {dashboard.AnomalyCount}");
        sb.AppendLine($"عدد مقترحات إعادة الطلب: {dashboard.ReorderSuggestionsCount}");
        sb.AppendLine($"القيمة التقديرية الإجمالية للمخزون (بسعر الشراء): {dashboard.TotalInventoryValue:0.##}");

        sb.AppendLine();
        sb.AppendLine("=== منتجات دون الحد الأدنى للمخزون (حتى 30) ===");
        if (lowStockProducts.Count == 0)
            sb.AppendLine("لا يوجد.");
        else
            foreach (var p in lowStockProducts)
                sb.AppendLine($"- {p.Name}: المخزون الحالي {p.CurrentStock:0.##}، الحد الأدنى {p.MinimumStock:0.##}");

        sb.AppendLine();
        sb.AppendLine("=== مقترحات إعادة الطلب (حتى 20، الأعلى أولوية أولًا) ===");
        if (reorderSuggestions.Count == 0)
            sb.AppendLine("لا يوجد.");
        else
            foreach (var s in reorderSuggestions.Take(20))
                sb.AppendLine($"- {s.ProductName}: أولوية {s.Urgency}، المخزون الحالي {s.CurrentStock:0.##}، الكمية المقترحة للطلب {s.SuggestedReorderQty:0.##}" +
                    (s.DaysUntilStockout is not null ? $"، أيام متبقية قبل النفاد ~{s.DaysUntilStockout}" : "") +
                    (s.SupplierName is not null ? $"، المورد المفضّل: {s.SupplierName}" : ""));

        sb.AppendLine();
        sb.AppendLine("=== حركات مخزون غير معتادة (آخر 20) ===");
        if (anomalies.Count == 0)
            sb.AppendLine("لا يوجد.");
        else
            foreach (var a in anomalies.Take(20))
                sb.AppendLine($"- {a.ProductName} بتاريخ {a.Date:yyyy-MM-dd}: {a.AnomalyType} — {a.Description}");

        sb.AppendLine();
        sb.AppendLine("=== منتجات منتهية أو قريبة من الانتهاء (حتى 30) ===");
        if (expiring.Count == 0)
            sb.AppendLine("لا يوجد.");
        else
            foreach (var p in expiring)
                sb.AppendLine($"- {p.Name}: {(p.IsExpired ? "منتهي الصلاحية" : "قريب من الانتهاء")} بتاريخ {p.ExpiryDate:yyyy-MM-dd}");

        return sb.ToString();
    }

    private static AssistantChatResponseDto BuildHelpReply(string? prefix = null)
    {
        var reply = (prefix is null ? "" : prefix + "\n") +
            "يمكنني مساعدتك في: المخزون المنخفض، مقترحات إعادة الطلب، الحركات غير المعتادة (شذوذ)، المنتجات القريبة من الانتهاء، وقيمة المخزون الإجمالية. يمكنك أيضًا كتابة اسم منتج مباشرة للاستعلام عنه.";
        return new AssistantChatResponseDto(reply, "help", Array.Empty<AssistantChatRowDto>());
    }

    private static bool ContainsAny(string text, params string[] keywords)
        => keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static int UrgencyRank(string urgency) => urgency switch
    {
        "حرج" => 0,
        "عاجل" => 1,
        "متوسط" => 2,
        _ => 3
    };
}
