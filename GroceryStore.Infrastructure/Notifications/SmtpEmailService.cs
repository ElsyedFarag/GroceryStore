using System.Net;
using System.Net.Mail;
using GroceryStore.Application.Interfaces;
using GroceryStore.Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GroceryStore.Infrastructure.Notifications;

/// <summary>
/// Sends admin alert emails over SMTP using the built-in System.Net.Mail client (no extra
/// package dependency needed). Configured via the "Email" section of appsettings.json.
/// </summary>
public class SmtpEmailService : IEmailService
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IOptionsSnapshot<EmailOptions> options, ILogger<SmtpEmailService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool IsEnabled =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.SmtpHost)
        && !string.IsNullOrWhiteSpace(_options.FromAddress)
        && _options.AdminRecipients.Count > 0;

    public async Task SendToAdminsAsync(string subject, string body, CancellationToken ct = default)
    {
        if (!IsEnabled)
        {
            _logger.LogDebug("Email alerts are not configured; skipping send of '{Subject}'.", subject);
            return;
        }

        using var message = new MailMessage
        {
            From = new MailAddress(_options.FromAddress, _options.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = true
        };

        foreach (var recipient in _options.AdminRecipients)
            message.To.Add(recipient);

        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
        {
            EnableSsl = _options.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(_options.SmtpUsername))
            client.Credentials = new NetworkCredential(_options.SmtpUsername, _options.SmtpPassword);

        ct.ThrowIfCancellationRequested();
        await client.SendMailAsync(message, ct);

        _logger.LogInformation("Sent admin alert email '{Subject}' to {Count} recipient(s).", subject, _options.AdminRecipients.Count);
    }
}
