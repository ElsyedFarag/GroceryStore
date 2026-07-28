using GroceryStore.Application.Common;

namespace GroceryStore.Application.Interfaces;

/// <summary>
/// Thin abstraction over an external AI/LLM provider's chat/completion endpoint, so the app can
/// be pointed at OpenAI, Anthropic, or any OpenAI-Chat-Completions-compatible server (Groq,
/// DeepSeek, OpenRouter, a local Ollama/LM Studio instance, etc.) by changing Settings only —
/// no code change or redeploy needed. Configured from the "Ai" section of appsettings.json
/// (Settings screen → المساعد الذكي (AI) tab), see AiOptions.
///
/// Implementations must be safe to call even when disabled/unconfigured: they should return a
/// Result.Failure rather than throwing, so callers (e.g. InventoryAssistantService) can fall back
/// to their offline, rule-based behaviour without special-casing exceptions.
/// </summary>
public interface IAiChatClient
{
    /// <summary>True when the feature is enabled in Settings and has the minimum configuration
    /// (model, and an API key unless the provider is a Custom endpoint that doesn't require one)
    /// needed to attempt a call.</summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Sends a single-turn chat request: <paramref name="systemPrompt"/> carries grounding
    /// context (e.g. the store's current inventory data) and behaviour instructions, and
    /// <paramref name="userMessage"/> is the free-text question to answer. Returns the model's
    /// reply as plain text, or a Result.Failure with a human-readable (Arabic) reason on any
    /// configuration, network, or provider-side error.
    /// </summary>
    Task<Result<string>> CompleteAsync(string systemPrompt, string userMessage, CancellationToken ct = default);
}
