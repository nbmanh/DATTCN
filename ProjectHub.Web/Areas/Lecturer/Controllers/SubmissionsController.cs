using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;

using System.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class SubmissionsController(AppDbContext db, IWebHostEnvironment environment, IPlagiarismService plagiarism) : Controller
{
    public async Task<IActionResult> Index(string? status = null)
    {
        ViewData["Nav"] = "submissions";
        ViewData["Title"] = "Bài nộp";
        ViewData["Section"] = "Bài nộp";
        var lecturerId = User.GetUserId();
        ViewBag.MakeupTeams = await db.Teams.AsNoTracking().Where(item => item.Topic != null
                && item.Topic.LecturerId == lecturerId && item.Semester.IsActive && !item.Semester.IsArchived)
            .OrderBy(item => item.Name).Select(item => new LecturerMakeupTeamLink(item.Id, item.Name, item.Topic!.Title))
            .ToListAsync();
        var items = await db.Submissions.AsNoTracking()
            .Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Team).ThenInclude(item => item.Semester)
            .Include(item => item.Milestone)
            .Include(item => item.SubmittedBy)
            .Include(item => item.FeedbackBy)
            .Include(item => item.Comments).ThenInclude(item => item.Author)
            .Where(item => item.Team.Topic != null &&
                (item.Team.Topic.LecturerId == lecturerId || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId)))
            .OrderByDescending(item => item.SubmittedAt)
            .ToListAsync();
        ViewBag.SubmittedCount = items.Count;
        ViewBag.LateCount = items.Count(item => item.IsLate);
        ViewBag.PendingReviewCount = items.Count(item => !item.FeedbackAt.HasValue);
        var filter = status?.Trim().ToLowerInvariant() switch
        {
            "late" => "late",
            "pending" => "pending",
            "reviewed" => "reviewed",
            _ => "all"
        };
        ViewBag.SubmissionFilter = filter;
        var filteredItems = filter switch
        {
            "late" => items.Where(item => item.IsLate).ToList(),
            "pending" => items.Where(item => !item.FeedbackAt.HasValue).ToList(),
            "reviewed" => items.Where(item => item.FeedbackAt.HasValue).ToList(),
            _ => items
        };

        var now = DateTimeOffset.UtcNow;
        var activeTeams = await db.Teams.AsNoTracking()
            .Include(item => item.Topic)
            .Include(item => item.Members).ThenInclude(member => member.Student)
            .Where(item => item.Topic != null && item.Semester.IsActive && !item.Semester.IsArchived && !item.Semester.IsDeleted
                && (item.Topic.LecturerId == lecturerId || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == lecturerId)))
            .ToListAsync();
        var semesterIds = activeTeams.Select(item => item.SemesterId).Distinct().ToList();
        var milestones = await db.Milestones.AsNoTracking().Where(item => semesterIds.Contains(item.SemesterId)
                && item.DueAt <= now.AddDays(14))
            .OrderBy(item => item.DueAt).ToListAsync();
        var submittedMilestones = items.Select(item => (item.TeamId, item.MilestoneId)).ToHashSet();
        ViewBag.MissingSubmissions = activeTeams.SelectMany(team => milestones
                .Where(milestone => milestone.SemesterId == team.SemesterId && !submittedMilestones.Contains((team.Id, milestone.Id)))
                .Select(milestone => new LecturerSubmissionTask(team.Name, team.Topic!.Title, milestone.Title, milestone.DueAt,
                    milestone.DueAt < now, string.Join(", ", team.Members.Select(member => member.Student.FullName)))))
            .OrderBy(task => task.DueAt).ToList();
        return View(filteredItems);
    }

    [HttpGet]
    public async Task<IActionResult> Makeup(Guid teamId, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var team = await db.Teams.AsNoTracking().Include(item => item.Topic).Include(item => item.Semester)
            .Include(item => item.Members).ThenInclude(member => member.Student)
            .FirstOrDefaultAsync(item => item.Id == teamId && item.Topic != null
                && item.Topic.LecturerId == lecturerId && item.Semester.IsActive && !item.Semester.IsArchived, ct);
        if (team is null) return NotFound();
        ViewData["Title"] = "Mở quyền nộp bù";
        ViewData["Section"] = "Bài nộp";
        ViewBag.Team = team;
        ViewBag.Milestones = await db.Milestones.AsNoTracking().Where(item => item.SemesterId == team.SemesterId)
            .OrderBy(item => item.SortOrder).ToListAsync(ct);
        ViewBag.Permissions = await db.SubmissionMakeupPermissions.AsNoTracking().Include(item => item.Student)
            .Include(item => item.Milestone).Where(item => item.Milestone.SemesterId == team.SemesterId
                && team.Members.Select(member => member.StudentId).Contains(item.StudentId))
            .OrderByDescending(item => item.ClosesAt).ToListAsync(ct);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenMakeup(Guid teamId, Guid studentId, Guid milestoneId,
        DateTimeOffset closesAt, string reason, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var team = await db.Teams.Include(item => item.Topic).Include(item => item.Semester).Include(item => item.Members)
            .FirstOrDefaultAsync(item => item.Id == teamId && item.Topic != null
                && item.Topic.LecturerId == lecturerId && item.Semester.IsActive && !item.Semester.IsArchived, ct);
        var milestone = team is null ? null : await db.Milestones.FirstOrDefaultAsync(item => item.Id == milestoneId
            && item.SemesterId == team.SemesterId, ct);
        if (team is null || milestone is null || !team.Members.Any(item => item.StudentId == studentId)) return NotFound();
        var now = DateTimeOffset.UtcNow;
        if (closesAt <= now || closesAt > now.AddDays(30) || string.IsNullOrWhiteSpace(reason)
            || reason.Trim().Length < 5 || reason.Trim().Length > 1200)
        {
            TempData["Error"] = "Chọn hạn nộp trong 30 ngày tới và ghi lý do từ 5 đến 1.200 ký tự.";
            return RedirectToAction(nameof(Makeup), new { teamId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var permission = await db.SubmissionMakeupPermissions.FirstOrDefaultAsync(item => item.MilestoneId == milestoneId
            && item.StudentId == studentId, ct);
        if (permission is null)
        {
            permission = new SubmissionMakeupPermission
            {
                Id = Guid.NewGuid(), MilestoneId = milestoneId, StudentId = studentId,
                GrantedById = lecturerId, OpensAt = now, ClosesAt = closesAt,
                Reason = reason.Trim(), CreatedAt = now
            };
            db.SubmissionMakeupPermissions.Add(permission);
        }
        else
        {
            permission.GrantedById = lecturerId;
            permission.OpensAt = now;
            permission.ClosesAt = closesAt;
            permission.Reason = reason.Trim();
            permission.CreatedAt = now;
        }
        db.AddAuditLog(this, "Mở quyền nộp bù", "SubmissionMakeupPermission", permission.Id.ToString(),
            $"Nhóm={team.Name}; sinh viên={studentId}; mốc={milestone.Title}; hạn={closesAt:O}; lý do={reason.Trim()}");
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = studentId, SemesterId = team.SemesterId,
            Title = "Đã mở quyền nộp bù", Body = $"Mốc {milestone.Title}; hạn nộp {closesAt.ToLocalTime():dd/MM/yyyy HH:mm}. {reason.Trim()}",
            Link = "/Student/Submissions/Create", CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã mở quyền nộp bù và thông báo cho sinh viên.";
        return RedirectToAction(nameof(Makeup), new { teamId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckPlagiarism(Guid id, CancellationToken ct)
    {
        if (!environment.IsDevelopment()) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        var lecturerId = User.GetUserId();
        var item = await db.Submissions.Include(row => row.Team).ThenInclude(row => row.Topic)
            .Include(row => row.Team).ThenInclude(row => row.Semester)
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (item?.Team.Topic is null) return NotFound();
        var canReview = item.Team.Topic.LecturerId == lecturerId
            || await db.ReviewerAssignments.AnyAsync(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId, ct);
        if (!canReview) return Forbid();
        if (!item.Team.Semester.IsActive || item.Team.Semester.IsArchived) return Conflict();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(item.StoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        await using var stream = System.IO.File.OpenRead(path);
        var result = await plagiarism.CheckAsync(stream, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Semesters.AnyAsync(semester => semester.Id == item.Team.SemesterId && semester.IsActive && !semester.IsArchived, ct))
        {
            await transaction.RollbackAsync(ct);
            return Conflict();
        }
        item.SimilarityPercent = result.SimilarityPercent;
        item.PlagiarismCheckedAt = result.CheckedAt;
        item.PlagiarismProvider = result.Provider;
        db.AddAuditLog(this, "Kiểm tra trùng lặp mô phỏng", "Submission", item.Id.ToString(),
            $"Tỷ lệ={result.SimilarityPercent:0.00}%; nguồn={result.Provider}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Kết quả mô phỏng: {result.SimilarityPercent:0.00}% trùng lặp. Kết quả này không phải kiểm tra đạo văn chính thức.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, string feedback, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(feedback) || feedback.Trim().Length > 2000)
        {
            TempData["Error"] = "Nhận xét phải có nội dung và không dài quá 2.000 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        var lecturerId = User.GetUserId();
        var item = await db.Submissions
            .Include(row => row.Team).ThenInclude(row => row.Topic)
            .Include(row => row.Team).ThenInclude(row => row.Semester)
            .Include(row => row.Team).ThenInclude(row => row.Members)
            .FirstOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (item?.Team.Topic is null)
            return NotFound();
        if (!item.Team.Semester.IsActive || item.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể sửa nhận xét bài nộp.";
            return RedirectToAction(nameof(Index));
        }

        var isAdvisor = item.Team.Topic.LecturerId == lecturerId;
        var isReviewer = await db.ReviewerAssignments.AnyAsync(
            assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId,
            cancellationToken);
        if (!isAdvisor && !isReviewer)
            return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.Semesters.AnyAsync(semester => semester.Id == item.Team.SemesterId && semester.IsActive && !semester.IsArchived, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể sửa nhận xét bài nộp.";
            return RedirectToAction(nameof(Index));
        }

        item.Feedback = feedback.Trim();
        item.FeedbackById = lecturerId;
        item.FeedbackAt = DateTimeOffset.UtcNow;
        db.AddAuditLog(this, "Gửi nhận xét bài nộp", "Submission", item.Id.ToString(),
            $"Nhóm={item.Team.Name}; mốc={item.MilestoneId}; phiên bản={item.VersionNumber}; vai trò={(isAdvisor ? "hướng dẫn" : "phản biện")}");
        foreach (var member in item.Team.Members)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = member.StudentId, SemesterId = item.Team.SemesterId,
                Title = "Có nhận xét mới cho bài nộp",
                Body = $"Giảng viên đã nhận xét phiên bản {item.VersionNumber}.",
                Link = "/Student/Submissions", CreatedAt = item.FeedbackAt.Value
            });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = "Đã gửi nhận xét cho nhóm.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Download(Guid id)
    {
        var lecturerId = User.GetUserId();
        var item = await db.Submissions
            .Include(row => row.Team).ThenInclude(row => row.Topic)
            .FirstOrDefaultAsync(row => row.Id == id);
        if (item is null || item.Team.Topic is null)
            return NotFound();
        var isAdvisor = item.Team.Topic.LecturerId == lecturerId;
        var isReviewer = await db.ReviewerAssignments.AnyAsync(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId);
        if (!isAdvisor && !isReviewer)
            return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(item.StoredFileName));
        if (!System.IO.File.Exists(path))
            return NotFound();
        return PhysicalFile(path, "application/octet-stream", item.OriginalFileName);
    }

    public async Task<IActionResult> Preview(Guid id)
    {
        var lecturerId = User.GetUserId();
        var item = await db.Submissions.AsNoTracking()
            .Include(row => row.Team).ThenInclude(row => row.Topic)
            .FirstOrDefaultAsync(row => row.Id == id);
        if (item?.Team.Topic is null)
            return NotFound();
        var isAdvisor = item.Team.Topic.LecturerId == lecturerId;
        var isReviewer = await db.ReviewerAssignments.AnyAsync(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId);
        if (!isAdvisor && !isReviewer)
            return NotFound();
        if (!Path.GetExtension(item.OriginalFileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Xem trước trực tiếp chỉ hỗ trợ PDF. Hãy tải tệp xuống để mở.");

        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", item.StoredFileName);
        if (!System.IO.File.Exists(path))
            return NotFound();
        return File(System.IO.File.OpenRead(path), "application/pdf", enableRangeProcessing: true);
    }
}
