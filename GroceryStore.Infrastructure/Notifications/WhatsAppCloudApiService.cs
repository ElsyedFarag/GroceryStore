using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GroceryStore.Application.Common;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.Notifications;

/// <summary>
/// Sends invoice notifications over Meta's official WhatsApp Cloud API (Graph API —
/// https://developers.facebook.com/docs/whatsapp/cloud-api). Configured via the "WhatsApp"
/// section of appsettings.json (Settings screen → تكامل واتساب).
///
/// Sending a document takes two calls: the PDF is first uploaded to
/// POST /{phone-number-id}/media, then referenced by the returned media id in a normal
/// POST /{phone-number-id}/messages document message. Text messages go straight to the second
/// endpoint.
/// </summary>
public class WhatsAppCloudApiService : IWhatsAppService
{
    private readonly HttpClient _http;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<WhatsAppCloudApiService> _logger;

    public WhatsAppCloudApiService(IHttpClientFactory httpClientFactory, IOptionsSnapshot<WhatsAppOptions> options, ILogger<WhatsAppCloudApiService> logger)
    {
        _http = httpClientFactory.CreateClient(nameof(WhatsAppCloudApiService));
        _options = options.Value;
        _logger = logger;
    }

    public bool IsEnabled =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.PhoneNumberId)
        && !string.IsNullOrWhiteSpace(_options.AccessToken);

    private string BaseUrl =>
        $"https://graph.facebook.com/{(string.IsNullOrWhiteSpace(_options.ApiVersion) ? "v20.0" : _options.ApiVersion)}/{_options.PhoneNumberId}";

    public async Task<Result> SendTextAsync(string phoneNumber, string message, CancellationToken ct = default)
    {
        if (!IsEnabled)
            return Result.Failure("لم يتم تفعيل أو إعداد تكامل واتساب (WhatsApp Cloud API) بعد.");

        var to = NormalizePhone(phoneNumber);
        if (to is null)
            return Result.Failure("رقم هاتف العميل غير صالح لإرسال رسالة واتساب.");

        var payload = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to,
            type = "text",
            text = new { preview_url = false, body = message }
        };

        return await PostMessageAsync(payload, ct);
    }

    public async Task<Result> SendDocumentAsync(string phoneNumber, string caption, byte[] fileBytes, string fileName, CancellationToken ct = default)
    {
        if (!IsEnabled)
            return Result.Failure("لم يتم تفعيل أو إعداد تكامل واتساب (WhatsApp Cloud API) بعد.");

        var to = NormalizePhone(phoneNumber);
        if (to is null)
            return Result.Failure("رقم هاتف العميل غير صالح لإرسال رسالة واتساب.");

        var uploadResult = await UploadMediaAsync(fileBytes, fileName, ct);
        if (!uploadResult.Succeeded || string.IsNullOrWhiteSpace(uploadResult.Data))
            return Result.Failure(uploadResult.Errors);

        var payload = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to,
            type = "document",
            document = new { id = uploadResult.Data, filename = fileName, caption }
        };

        return await PostMessageAsync(payload, ct);
    }

    private async Task<Result<string>> UploadMediaAsync(byte[] fileBytes, string fileName, CancellationToken ct)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            using var fileContent = new ByteArrayContent(fileBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            content.Add(fileContent, "file", fileName);
            content.Add(new StringContent("whatsapp"), "messaging_product");
            content.Add(new StringContent("application/pdf"), "type");

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/media") { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);

            using var response = await _http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("WhatsApp media upload failed ({Status}): {Body}", response.StatusCode, body);
                return Result<string>.Failure($"فشل رفع ملف الفاتورة إلى واتساب: {ExtractErrorMessage(body)}");
            }

            using var doc = JsonDocument.Parse(body);
            var mediaId = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;

            return string.IsNullOrWhiteSpace(mediaId)
                ? Result<string>.Failure("لم يتم استلام معرّف الملف من واتساب.")
                : Result<string>.Success(mediaId!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WhatsApp media upload threw an exception.");
            return Result<string>.Failure($"تعذّر الاتصال بواتساب: {ex.Message}");
        }
    }

    private async Task<Result> PostMessageAsync(object payload, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/messages")
            {
                Content = JsonContent.Create(payload)
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);

            using var response = await _http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("WhatsApp send message failed ({Status}): {Body}", response.StatusCode, body);
                return Result.Failure($"فشل إرسال رسالة واتساب: {ExtractErrorMessage(body)}");
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WhatsApp send message threw an exception.");
            return Result.Failure($"تعذّر الاتصال بواتساب: {ex.Message}");
        }
    }

    private static string ExtractErrorMessage(string responseBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (doc.RootElement.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var msg))
                return msg.GetString() ?? responseBody;
        }
        catch
        {
            // Response wasn't JSON (e.g. an HTML error page from a proxy) — fall through and return it raw.
        }

        return responseBody;
    }

    /// <summary>
    /// WhatsApp Cloud API expects numbers in full international format with no leading '+', spaces,
    /// or symbols (e.g. "201012345678"). Local numbers stored as "01012345678" are converted using
    /// the store's configured default country code (Settings → تكامل واتساب).
    /// </summary>
    private string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length < 8) return null;

        if (digits.StartsWith("00")) digits = digits[2..];

        if (digits.StartsWith('0') && !string.IsNullOrWhiteSpace(_options.DefaultCountryCode))
            digits = _options.DefaultCountryCode!.TrimStart('+') + digits[1..];

        return digits;
    }
}
