using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace InventoryApi.Services;

/// <summary>Sends alert messages by email (SMTP) and/or Telegram, depending on appsettings.json.</summary>
public class NotificationService
{
    private readonly NotificationOptions _options;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(IOptions<NotificationOptions> options, IHttpClientFactory httpFactory,
        ILogger<NotificationService> logger)
    {
        _options = options.Value;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public bool AnyChannelEnabled => _options.Email.Enabled || _options.Telegram.Enabled;

    /// <summary>Returns true when at least one channel delivered the message.</summary>
    public async Task<bool> SendAsync(string subject, string body, CancellationToken ct = default)
    {
        var sent = false;
        if (_options.Email.Enabled) sent |= await SendEmailAsync(subject, body, ct);
        if (_options.Telegram.Enabled) sent |= await SendTelegramAsync(subject, body, ct);
        return sent;
    }

    private async Task<bool> SendEmailAsync(string subject, string body, CancellationToken ct)
    {
        var e = _options.Email;
        try
        {
            if (string.IsNullOrWhiteSpace(e.Host) || string.IsNullOrWhiteSpace(e.From) || string.IsNullOrWhiteSpace(e.To))
            {
                _logger.LogWarning("Email notifications are enabled but Host/From/To are not configured.");
                return false;
            }

            using var client = new SmtpClient(e.Host, e.Port)
            {
                EnableSsl = e.UseSsl,
                Credentials = string.IsNullOrWhiteSpace(e.User) ? null : new NetworkCredential(e.User, e.Password)
            };

            using var message = new MailMessage { From = new MailAddress(e.From), Subject = subject, Body = body };
            foreach (var to in e.To.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                message.To.Add(to);

            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not send the alert email.");
            return false;
        }
    }

    private async Task<bool> SendTelegramAsync(string subject, string body, CancellationToken ct)
    {
        var t = _options.Telegram;
        try
        {
            if (string.IsNullOrWhiteSpace(t.BotToken) || string.IsNullOrWhiteSpace(t.ChatId))
            {
                _logger.LogWarning("Telegram notifications are enabled but BotToken/ChatId are not configured.");
                return false;
            }

            var text = $"{subject}\n\n{body}";
            if (text.Length > 4000) text = text[..4000];

            var client = _httpFactory.CreateClient();
            var response = await client.PostAsJsonAsync(
                $"https://api.telegram.org/bot{t.BotToken}/sendMessage",
                new { chat_id = t.ChatId, text }, ct);

            if (!response.IsSuccessStatusCode)
                _logger.LogError("Telegram returned {Status}.", (int)response.StatusCode);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not send the Telegram message.");
            return false;
        }
    }
}
