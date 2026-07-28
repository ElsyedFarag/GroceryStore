using GroceryStore.Application.DTOs;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// "AI Inventory Assistant". Reorder suggestions and anomaly detection always run on rules/basic
/// statistics computed over the store's own data (sales history, stock levels, adjustment history),
/// so they work fully offline with no API key. AskAsync can optionally be answered by an external
/// AI/LLM provider (OpenAI, Anthropic, or any OpenAI-compatible endpoint — configured in Settings,
/// see IAiChatClient/AiOptions) for more natural, flexible free-text answers; when that's disabled
/// or unavailable, AskAsync falls back to offline keyword-based matching over the same data.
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
