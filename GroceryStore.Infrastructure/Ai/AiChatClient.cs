using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GroceryStore.Application.Common;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.Ai;

/// <summary>
/// Calls an external AI/LLM provider to answer Inventory Assistant chat questions. Configured
/// entirely from Settings (see AiOptions) — no code change needed to switch provider or model.
///
/// Supported Provider values:
///  - "OpenAI": calls the official OpenAI Chat Completions API (api.openai.com).
///  - "Anthropic": calls the official Anthropic Messages API (api.anthropic.com).
///  - "Custom": calls any OpenAI-Chat-Completions-compatible server at AiOptions.BaseUrl — this
///    covers most third-party/self-hosted options (Groq, DeepSeek, OpenRouter, Ollama, LM Studio, ...).
///
/// On any failure (disabled, misconfigured, network error, non-success HTTP status), returns
/// Result&lt;string&gt;.Failure instead of throwing, so InventoryAssistantService can fall back to
/// its offline rule-based answers without special handling.
/// </summary>
public class AiChatClient : IAiChatClient
{
    private readonly HttpClient _http;
    private readonly AiOptions _options;
    private readonly ILogger<AiChatClient> _logger;

    public AiChatClient(IHttpClientFactory httpClientFactory, IOptionsSnapshot<AiOptions> options, ILogger<AiChatClient> logger)
    {
        _http = httpClientFactory.CreateClient(nameof(AiChatClient));
        _options = options.Value;
        _logger = logger;
    }

    public bool IsEnabled =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.Model)
        && (!string.IsNullOrWhiteSpace(_options.ApiKey) || IsCustomProvider);

    private bool IsCustomProvider => string.Equals(_options.Provider, "Custom", StringComparison.OrdinalIgnoreCase);
    private bool IsAnthropicProvider => string.Equals(_options.Provider, "Anthropic", StringComparison.OrdinalIgnoreCase);

    public async Task<Result<string>> CompleteAsync(string systemPrompt, string userMessage, CancellationToken ct = default)
    {
        if (!IsEnabled)
            return Result<string>.Failure("لم يتم تفعيل أو إعداد الاتصال بمزوّد الذكاء الاصطناعي بعد (Settings → المساعد الذكي).");

        try
        {
            return IsAnthropicProvider
                ? await CallAnthropicAsync(systemPrompt, userMessage, ct)
                : await CallOpenAiCompatibleAsync(systemPrompt, userMessage, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("AI chat call timed out.");
            return Result<string>.Failure("انتهت مهلة الاتصال بمزوّد الذكاء الاصطناعي. حاول مرة أخرى.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI chat call threw an exception.");
            return Result<string>.Failure($"تعذّر الاتصال بمزوّد الذكاء الاصطناعي: {ex.Message}");
        }
    }

    /// <summary>OpenAI and any OpenAI-Chat-Completions-compatible "Custom" server share the same request/response shape.</summary>
    private async Task<Result<string>> CallOpenAiCompatibleAsync(string systemPrompt, string userMessage, CancellationToken ct)
    {
        var baseUrl = IsCustomProvider
            ? (_options.BaseUrl?.TrimEnd('/') ?? "")
            : "https://api.openai.com/v1";

        if (IsCustomProvider && string.IsNullOrWhiteSpace(baseUrl))
            return Result<string>.Failure("لم يتم إدخال عنوان الخادم (Base URL) الخاص بمزوّد الذكاء الاصطناعي المخصّص.");

        var payload = new
        {
            model = _options.Model,
            max_tokens = _options.MaxOutputTokens,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userMessage }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        using var response = await _http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("AI provider ({Provider}) call failed ({Status}): {Body}", _options.Provider, response.StatusCode, body);
            return Result<string>.Failure($"فشل الرد من مزوّد الذكاء الاصطناعي: {ExtractOpenAiErrorMessage(body)}");
        }

        using var doc = JsonDocument.Parse(body);
        var text = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        return string.IsNullOrWhiteSpace(text)
            ? Result<string>.Failure("استجاب مزوّد الذكاء الاصطناعي بدون محتوى.")
            : Result<string>.Success(text.Trim());
    }

    private async Task<Result<string>> CallAnthropicAsync(string systemPrompt, string userMessage, CancellationToken ct)
    {
        var payload = new
        {
            model = _options.Model,
            max_tokens = _options.MaxOutputTokens,
            system = systemPrompt,
            messages = new object[]
            {
                new { role = "user", content = userMessage }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("x-api-key", _options.ApiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");

        using var response = await _http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Anthropic call failed ({Status}): {Body}", response.StatusCode, body);
            return Result<string>.Failure($"فشل الرد من مزوّد الذكاء الاصطناعي: {ExtractAnthropicErrorMessage(body)}");
        }

        using var doc = JsonDocument.Parse(body);
        var text = doc.RootElement
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString();

        return string.IsNullOrWhiteSpace(text)
            ? Result<string>.Failure("استجاب مزوّد الذكاء الاصطناعي بدون محتوى.")
            : Result<string>.Success(text.Trim());
    }

    private static string ExtractOpenAiErrorMessage(string responseBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (doc.RootElement.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var msg))
                    return msg.GetString() ?? responseBody;
                if (error.ValueKind == JsonValueKind.String)
                    return error.GetString() ?? responseBody;
            }
        }
        catch
        {
            // Response wasn't JSON (e.g. an HTML error page from a proxy) — fall through and return it raw.
        }

        return responseBody;
    }

    private static string ExtractAnthropicErrorMessage(string responseBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (doc.RootElement.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var msg))
                return msg.GetString() ?? responseBody;
        }
        catch
        {
            // Response wasn't JSON — fall through and return it raw.
        }

        return responseBody;
    }
}
