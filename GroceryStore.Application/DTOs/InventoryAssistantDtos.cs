namespace GroceryStore.Application.DTOs;

/// <summary>A product the assistant recommends reordering soon, based on recent sales velocity.</summary>
public record ReorderSuggestionDto(
    int ProductId,
    string ProductName,
    string CategoryName,
    decimal CurrentStock,
    decimal MinimumStock,
    decimal AvgDailySales,
    int? DaysUntilStockout,
    decimal SuggestedReorderQty,
    string? SupplierName,
    string Urgency);

/// <summary>A stock movement (or pattern of movements) that looks statistically unusual and may warrant a manual check.</summary>
public record InventoryAnomalyDto(
    int ProductId,
    string ProductName,
    DateTime Date,
    string AnomalyType,
    string Description,
    decimal SeverityPercent);

/// <summary>Summary numbers + top items shown on the assistant's dashboard page and the sidebar widget.</summary>
public record AssistantDashboardDto(
    int LowStockCount,
    int NearExpiryCount,
    int ExpiredCount,
    int AnomalyCount,
    int ReorderSuggestionsCount,
    decimal TotalInventoryValue,
    IReadOnlyList<ReorderSuggestionDto> TopReorderSuggestions,
    IReadOnlyList<InventoryAnomalyDto> RecentAnomalies);

/// <summary>One row of supporting data attached to a chat reply (e.g. a product + its current stock).</summary>
public record AssistantChatRowDto(string Title, string Detail, string Value);

/// <summary>The assistant's reply to a free-text question, built entirely from rule-based keyword matching (no external AI call).</summary>
public record AssistantChatResponseDto(string Reply, string Intent, IReadOnlyList<AssistantChatRowDto> Rows);
