using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class InternshipCommentsController(AppDbContext db) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid? reportId, Guid? logId, string? body, string? returnUrl, CancellationToken ct)
    {
        if ((reportId.HasValue == logId.HasValue) || string.IsNullOrWhiteSpace(body) || body.Trim().Length > 3000)
        {
            TempData["Error"] = "Nhập nội dung trao đổi, tối đa 3.000 ký tự.";
            return Back(returnUrl);
        }

        var context = reportId.HasValue
            ? await db.InternshipReports.AsNoTracking().Where(item => item.Id == reportId.Value)
                .Select(item => new CommentTarget(item.PlacementId, item.Placement.SemesterId, item.Placement.Semester.IsActive, item.Placement.Semester.IsArchived, item.Placement.IsApproved,
                    item.Placement.StudentId, item.Placement.FacultyAdvisorId, item.Placement.CompanyMentorId,
                    item.Placement.Company.AccountUserId, item.Placement.Company.IsActive, item.Placement.Company.IsApproved,
                    item.Placement.Semester.Department)).FirstOrDefaultAsync(ct)
            : await db.InternshipLogs.AsNoTracking().Where(item => item.Id == logId!.Value)
                .Select(item => new CommentTarget(item.PlacementId, item.Placement.SemesterId, item.Placement.Semester.IsActive, item.Placement.Semester.IsArchived, item.Placement.IsApproved,
                    item.Placement.StudentId, item.Placement.FacultyAdvisorId, item.Placement.CompanyMentorId,
                    item.Placement.Company.AccountUserId, item.Placement.Company.IsActive, item.Placement.Company.IsApproved,
                    item.Placement.Semester.Department)).FirstOrDefaultAsync(ct);

        if (context is null) return NotFound();
        if (!await CanCommentAsync(context, ct)) return Forbid();
        if (!context.SemesterIsActive || context.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể trao đổi thêm.";
            return Back(returnUrl);
        }

        var authorId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;
        var comment = new InternshipRecordComment
        {
            Id = Guid.NewGuid(), ReportId = reportId, LogId = logId, AuthorId = authorId,
            Body = body.Trim(), CreatedAt = now
        };
        db.InternshipRecordComments.Add(comment);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = authorId, Action = "Gửi trao đổi thực tập",
            EntityType = reportId.HasValue ? "Báo cáo thực tập" : "Nhật ký thực tập",
            EntityId = reportId?.ToString() ?? logId!.Value.ToString(),
            Details = $"CommentId={comment.Id}; PlacementId={context.PlacementId}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = now
        });

        var targets = new[] { context.StudentId, context.FacultyAdvisorId, context.CompanyMentorId, context.CompanyAccountUserId }
            .Where(id => id.HasValue && id.Value != authorId).Select(id => id!.Value).Distinct();
        var recordLabel = reportId.HasValue ? "báo cáo" : "nhật ký";
        var link = User.IsInRole("Student") ? "/Student/Internships/Placement"
            : User.IsInRole("Lecturer") ? "/Lecturer/Internships"
            : "/Enterprise/Opportunities#enterprise-" + (reportId.HasValue ? "reports" : "logs");
        foreach (var targetId in targets)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = targetId, SemesterId = context.SemesterId,
                Title = $"Trao đổi mới về {recordLabel}", Body = body.Trim(), Link = link, CreatedAt = now
            });

        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã gửi trao đổi.";
        return Back(returnUrl);
    }

    private async Task<bool> CanCommentAsync(CommentTarget target, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!target.PlacementApproved) return false;
        if (User.IsInRole("Student")) return target.StudentId == userId;
        if (User.IsInRole("Lecturer")) return target.FacultyAdvisorId == userId;
        if (User.IsInRole("EnterpriseMentor"))
            return target.CompanyIsActive && target.CompanyIsApproved
                && (target.CompanyMentorId == userId || target.CompanyAccountUserId == userId);
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager")) return true;
        if (!User.IsInRole("DepartmentHead")) return false;
        var department = await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.Department).FirstOrDefaultAsync(ct);
        return !string.IsNullOrWhiteSpace(department)
            && string.Equals(department.Trim(), target.Department?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private IActionResult Back(string? returnUrl) => Url.IsLocalUrl(returnUrl)
        ? Redirect(returnUrl!)
        : RedirectToAction("Index", "Home");

    private sealed record CommentTarget(Guid PlacementId, Guid SemesterId, bool SemesterIsActive, bool IsArchived, bool PlacementApproved,
        Guid StudentId, Guid? FacultyAdvisorId, Guid? CompanyMentorId, Guid? CompanyAccountUserId,
        bool CompanyIsActive, bool CompanyIsApproved, string? Department);
}
