using System.Net;
using System.Net.Mail;

namespace ProjectHub.Web.Services;

public sealed class SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger)
{
    private string Host => configuration["Email:SmtpHost"]?.Trim() ?? "";
    private string From => configuration["Email:From"]?.Trim() ?? "";
    public bool IsConfigured => Host.Length > 0 && From.Length > 0;

    public async Task<bool> SendAsync(string recipient, string subject, string body, CancellationToken ct)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(recipient)) return false;
        try
        {
            var port = configuration.GetValue<int?>("Email:Port") ?? 587;
            using var message = new MailMessage(From, recipient, subject, AddPublicLink(body)) { IsBodyHtml = false };
            using var client = new SmtpClient(Host, port)
            {
                EnableSsl = configuration.GetValue("Email:EnableSsl", true),
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 15000
            };
            var username = configuration["Email:UserName"];
            var password = configuration["Email:Password"];
            if (!string.IsNullOrWhiteSpace(username)) client.Credentials = new NetworkCredential(username, password);
            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMTP delivery failed for a notification message.");
            return false;
        }
    }

    private string AddPublicLink(string body)
    {
        var baseUrl = configuration["Email:PublicBaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)) return body;
        var path = body.Split('\n').FirstOrDefault(x => x.StartsWith("/", StringComparison.Ordinal));
        return path is null ? body : $"{body}\n\nMở ProjectHub: {baseUrl}{path}";
    }
}
