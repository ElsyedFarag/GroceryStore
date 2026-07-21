using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Rule-based / statistical "AI Inventory Assistant". Deliberately has no external AI/LLM dependency:
/// every answer is derived from the store's own data (sales history, stock levels, adjustment history)
/// using simple thresholds and keyword matching, so it works fully offline with no API key.
/// </summary>
public interface IInventoryAssistantService
{
    /// <summary>Summary numbers + top items for the assistant dashboard and the sidebar widget.</summary>
    Task<AssistantDashboardDto> GetDashboardAsync(CancellationToken ct = default);

    /// <summary>Products likely to run out soon, with a suggested reorder quantity based on recent sales velocity.</summary>
    Task<IReadOnlyList<ReorderSuggestionDto>> GetReorderSuggestionsAsync(CancellationToken ct = default);

    /// <summary>Stock movements that look statistically unusual (large one-off adjustments, repeated shrinkage patterns).</summary>
    Task<IReadOnlyList<InventoryAnomalyDto>> GetAnomaliesAsync(CancellationToken ct = default);

    /// <summary>Answers a free-text question (Arabic or English) about inventory using keyword-based intent matching.</summary>
    Task<AssistantChatResponseDto> AskAsync(string message, CancellationToken ct = default);
}
