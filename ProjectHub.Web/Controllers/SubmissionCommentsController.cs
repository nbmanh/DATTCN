using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class SubmissionCommentsController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid submissionId, string? body, string? returnUrl, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var submission = await db.Submissions
            .Include(item => item.Team).ThenInclude(team => team.Members)
            .Include(item => item.Team).ThenInclude(team => team.Topic)
            .Include(item => item.Team).ThenInclude(team => team.Semester)
            .Include(item => item.Team).ThenInclude(team => team.ReviewerAssignment)
            .Include(item => item.Milestone)
            .FirstOrDefaultAsync(item => item.Id == submissionId, ct);
        if (submission is null) return NotFound();
        var userId = User.GetUserId();
        var semester = submission.Team.Semester;
        if (!semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể gửi góp ý mới.";
            return Back(returnUrl);
        }
        if (!await CanCommentAsync(submission, userId, ct)) return Forbid();
        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > 3000)
        {
            TempData["Error"] = "Góp ý phải có nội dung và không dài quá 3.000 ký tự.";
            return Back(returnUrl);
        }

        var author = await users.FindByIdAsync(userId.ToString());
        var authorName = author?.FullName ?? "Người dùng";
        var now = DateTimeOffset.UtcNow;
        var comment = new SubmissionComment
        {
            Id = Guid.NewGuid(), SubmissionId = submissionId, AuthorId = userId,
            Body = body.Trim(), CreatedAt = now
        };
        db.SubmissionComments.Add(comment);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = userId, Action = "Gửi góp ý theo phiên bản bài nộp",
            EntityType = "Submission", EntityId = submission.Id.ToString(),
            Details = $"CommentId={comment.Id}; nhóm={submission.Team.Name}; mốc={submission.MilestoneId}; phiên bản={submission.VersionNumber}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = now
        });

        var recipients = new Dictionary<Guid, string>();
        foreach (var member in submission.Team.Members) recipients[member.StudentId] = "/Student/Submissions";
        if (submission.Team.Topic?.LecturerId is Guid advisorId) recipients[advisorId] = "/Lecturer/Submissions";
        if (submission.Team.ReviewerAssignment?.ReviewerId is Guid reviewerId) recipients[reviewerId] = "/Lecturer/Submissions";
        foreach (var recipient in recipients.Where(item => item.Key != userId))
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = recipient.Key, SemesterId = semester.Id,
                Title = "Có góp ý mới cho bài nộp",
                Body = $"{authorName} đã góp ý phiên bản {submission.VersionNumber} tại mốc {submission.Milestone.Title}.",
                Link = recipient.Value, CreatedAt = now
            });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã gửi góp ý cho phiên bản bài nộp.";
        return Back(returnUrl);
    }

    private async Task<bool> CanCommentAsync(Submission submission, Guid userId, CancellationToken ct)
    {
        if (User.IsInRole("Student") && submission.Team.Members.Any(member => member.StudentId == userId)) return true;
        if (User.IsInRole("Lecturer") && (submission.Team.Topic?.LecturerId == userId
            || submission.Team.ReviewerAssignment?.ReviewerId == userId)) return true;
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager")) return true;
        if (!User.IsInRole("DepartmentHead")) return false;
        var department = await db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => user.Department).FirstOrDefaultAsync(ct);
        return !string.IsNullOrWhiteSpace(department)
            && string.Equals(department.Trim(), submission.Team.Semester.Department.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private IActionResult Back(string? returnUrl) => Url.IsLocalUrl(returnUrl)
        ? Redirect(returnUrl!)
        : RedirectToAction("Index", "Home");
}
