using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;

namespace ProjectHub.Web.Services;

public sealed class NotificationEmailService(IServiceScopeFactory scopes, SmtpEmailSender email, ILogger<NotificationEmailService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!email.IsConfigured)
        {
            logger.LogInformation("Email notifications are disabled until SMTP host and sender are configured.");
            return;
        }
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await SendPendingAsync(stoppingToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process pending notification email."); }
            try { await timer.WaitForNextTickAsync(stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }

    private async Task SendPendingAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pending = await (from notification in db.AppNotifications
                             join user in db.Users on notification.UserId equals user.Id
                             where notification.EmailSentAt == null && user.EmailConfirmed && user.Email != null
                             orderby notification.CreatedAt
                             select new { Notification = notification, Email = user.Email! })
            .Take(100).ToListAsync(ct);
        foreach (var item in pending)
        {
            var body = $"{item.Notification.Body}\n\n{item.Notification.Link ?? ""}";
            if (await email.SendAsync(item.Email, $"ProjectHub · {item.Notification.Title}", body, ct))
            {
                item.Notification.EmailSentAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
