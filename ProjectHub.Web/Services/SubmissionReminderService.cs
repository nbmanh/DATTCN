using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Services;

public sealed class SubmissionReminderService(IServiceScopeFactory scopes, ILogger<SubmissionReminderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await NotifyDueSubmissionsAsync(stoppingToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process submission reminders."); }
            try { await NotifyInternshipProgressAsync(stoppingToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process internship reminders."); }
            try { await NotifyDueInternshipReportsAsync(stoppingToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process internship report reminders."); }
            try { await NotifyDueGradeAppealsAsync(stoppingToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process grade appeal reminders."); }
            try { await NotifyDueExceptionRequestsAsync(stoppingToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process exception request reminders."); }
            try { await timer.WaitForNextTickAsync(stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }

    private async Task NotifyDueSubmissionsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow; var milestones = await db.Milestones.Include(x => x.Semester)
            .Where(x => x.Semester.IsActive && !x.Semester.IsArchived && x.Semester.Kind == SemesterKind.Capstone && x.DueAt > now && x.DueAt <= now.AddHours(24)).ToListAsync(ct);
        foreach (var milestone in milestones)
        {
            var teams = await db.Teams.Include(x => x.Members).Where(x => x.SemesterId == milestone.SemesterId && x.TopicId != null && !x.Submissions.Any(s => s.MilestoneId == milestone.Id)).ToListAsync(ct);
            foreach (var userId in teams.SelectMany(x => x.Members).Select(x => x.StudentId).Distinct())
            {
                var exists = await db.AppNotifications.AnyAsync(x => x.UserId == userId && x.Title == "Sắp đến hạn nộp" && x.Body.Contains(milestone.Title) && x.CreatedAt >= now.AddDays(-1), ct);
                if (!exists) db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = userId, SemesterId = milestone.SemesterId, Title = "Sắp đến hạn nộp", Body = $"Mốc {milestone.Title} đến hạn {milestone.DueAt.ToLocalTime():dd/MM HH:mm}.", Link = "/Student/Submissions", CreatedAt = now });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task NotifyInternshipProgressAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var active = await db.InternshipPlacements.Include(x => x.Student)
            .Where(x => x.IsApproved && x.Semester.IsActive && !x.Semester.IsArchived && x.Semester.Kind == SemesterKind.Internship
                && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt >= now))
            .ToListAsync(ct);
        foreach (var placement in active)
        {
            var latestLog = await db.InternshipLogs.Where(x => x.PlacementId == placement.Id).MaxAsync(x => (DateOnly?)x.WorkDate, ct);
            if (latestLog is null || latestLog.Value <= today.AddDays(-7))
            {
                var targetUsers = new[] { placement.StudentId, placement.FacultyAdvisorId, placement.CompanyMentorId }.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
                foreach (var userId in targetUsers)
                {
                    var link = userId == placement.StudentId ? "/Student/Internships/Placement" : userId == placement.CompanyMentorId ? "/Enterprise/Opportunities" : "/Lecturer/Internships";
                    var exists = await db.AppNotifications.AnyAsync(x => x.UserId == userId && x.Title == "Cập nhật nhật ký thực tập" && x.Link == link && x.Body.Contains(placement.Student.FullName) && x.CreatedAt >= now.AddDays(-7), ct);
                    if (!exists) db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = userId, SemesterId = placement.SemesterId, Title = "Cập nhật nhật ký thực tập", Body = $"{placement.Student.FullName} chưa cập nhật nhật ký trong 7 ngày gần đây.", Link = link, CreatedAt = now });
                }
            }
        }

        var unattended = await db.InternshipLogs.Include(x => x.Placement).ThenInclude(x => x.Student)
            .Where(x => !x.IsAttendanceConfirmed && x.WorkDate <= today.AddDays(-2) && x.Placement.IsApproved
                && x.Placement.Semester.IsActive && !x.Placement.Semester.IsArchived && x.Placement.Semester.Kind == SemesterKind.Internship)
            .ToListAsync(ct);
        foreach (var log in unattended)
        {
            var userIds = new[] { log.Placement.CompanyMentorId, log.Placement.FacultyAdvisorId }.Where(x => x.HasValue).Select(x => x!.Value).Distinct();
            foreach (var userId in userIds)
            {
                var link = userId == log.Placement.CompanyMentorId ? "/Enterprise/Opportunities" : "/Lecturer/Internships";
                var body = $"Nhật ký ngày {log.WorkDate:dd/MM/yyyy} của {log.Placement.Student.FullName} cần xác nhận chuyên cần.";
                var exists = await db.AppNotifications.AnyAsync(x => x.UserId == userId && x.Title == "Xác nhận nhật ký thực tập" && x.Body == body && x.CreatedAt >= now.AddDays(-1), ct);
                if (!exists) db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = userId, SemesterId = log.Placement.SemesterId, Title = "Xác nhận nhật ký thực tập", Body = body, Link = link, CreatedAt = now });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task NotifyDueInternshipReportsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var placements = await db.InternshipPlacements
            .Include(item => item.Semester)
            .Include(item => item.Student)
            .Include(item => item.Company)
            .Where(item => item.IsApproved
                && item.Semester.Kind == SemesterKind.Internship
                && item.Semester.IsActive
                && !item.Semester.IsArchived
                && ((item.Semester.InternshipProgressReportDueAt != null && item.Semester.InternshipProgressReportDueAt <= now.AddHours(24))
                    || (item.Semester.InternshipFinalReportDueAt != null && item.Semester.InternshipFinalReportDueAt <= now.AddHours(24))))
            .ToListAsync(ct);

        foreach (var placement in placements)
        {
            var deadlines = new[]
            {
                (Kind: InternshipReportKind.Periodic, Label: "định kỳ", DueAt: placement.Semester.InternshipProgressReportDueAt),
                (Kind: InternshipReportKind.Final, Label: "cuối kỳ", DueAt: placement.Semester.InternshipFinalReportDueAt)
            };

            foreach (var deadline in deadlines)
            {
                if (deadline.DueAt is not DateTimeOffset dueAt || dueAt > now.AddHours(24)
                    || await db.InternshipReports.AnyAsync(report =>
                        report.PlacementId == placement.Id && report.Kind == deadline.Kind, ct))
                    continue;

                var title = "Nhắc nộp báo cáo thực tập";
                var link = "/Student/Internships/Placement";
                var dueText = dueAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
                var statusText = dueAt < now ? $"đã quá hạn từ {dueText}" : $"đến hạn {dueText}";
                var body = $"Báo cáo {deadline.Label} của đợt {placement.Semester.Name} tại {placement.Company.Name} {statusText}. Vui lòng nộp báo cáo.";
                var exists = await db.AppNotifications.AnyAsync(notification =>
                    notification.UserId == placement.StudentId
                    && notification.Title == title
                    && notification.Body == body
                    && notification.CreatedAt >= now.AddDays(-1), ct);
                if (exists) continue;

                db.AppNotifications.Add(new AppNotification
                {
                    Id = Guid.NewGuid(),
                    UserId = placement.StudentId,
                    SemesterId = placement.SemesterId,
                    Title = title,
                    Body = body,
                    Link = link,
                    CreatedAt = now
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task NotifyDueGradeAppealsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var dueAppeals = await db.GradeAppeals
            .Include(appeal => appeal.AssignedTo)
            .Where(appeal => appeal.Status == GradeAppealStatuses.Pending
                && appeal.AssignedToId != null
                && appeal.ResponseDueAt != null
                && appeal.ResponseDueAt <= now.AddHours(24)
                && appeal.AssignedTo!.IsActive)
            .ToListAsync(ct);

        foreach (var appeal in dueAppeals)
        {
            var link = $"/Admin/GradeAppeals#{appeal.Id}";
            var exists = await db.AppNotifications.AnyAsync(notification =>
                notification.UserId == appeal.AssignedToId
                && notification.Title == "Nhắc xử lý phúc khảo"
                && notification.Link == link
                && notification.CreatedAt >= now.AddDays(-1), ct);
            if (exists) continue;

            var overdue = appeal.ResponseDueAt!.Value < now;
            var dueText = appeal.ResponseDueAt.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(),
                UserId = appeal.AssignedToId!.Value,
                Title = "Nhắc xử lý phúc khảo",
                Body = overdue
                    ? $"Yêu cầu phúc khảo đã quá hạn phản hồi từ {dueText}. Vui lòng cập nhật kết quả."
                    : $"Yêu cầu phúc khảo sắp đến hạn phản hồi {dueText}.",
                Link = link,
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task NotifyDueExceptionRequestsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var dueRequests = await db.ExceptionRequests
            .Include(request => request.AssignedTo)
            .Where(request => request.Status == ExceptionRequestStatus.Pending
                && request.AssignedToId != null
                && request.ResponseDueAt != null
                && request.ResponseDueAt <= now.AddHours(24)
                && request.AssignedTo!.IsActive)
            .ToListAsync(ct);

        foreach (var request in dueRequests)
        {
            var link = $"/Admin/ExceptionRequests#{request.Id}";
            var exists = await db.AppNotifications.AnyAsync(notification =>
                notification.UserId == request.AssignedToId
                && notification.Title == "Nhắc xử lý yêu cầu phát sinh"
                && notification.Link == link
                && notification.CreatedAt >= now.AddDays(-1), ct);
            if (exists) continue;

            var overdue = request.ResponseDueAt!.Value < now;
            var dueText = request.ResponseDueAt.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = request.AssignedToId!.Value,
                SemesterId = request.SemesterId, Title = "Nhắc xử lý yêu cầu phát sinh",
                Body = overdue
                    ? $"Yêu cầu đã quá hạn phản hồi từ {dueText}. Vui lòng cập nhật kết quả."
                    : $"Yêu cầu sắp đến hạn phản hồi {dueText}.",
                Link = link, CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
