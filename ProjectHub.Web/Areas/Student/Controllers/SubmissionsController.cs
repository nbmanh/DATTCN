using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class SubmissionsController(AppDbContext db, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId)
    {
        ViewData["Nav"] = "submissions";
        ViewData["Title"] = "Bài nộp";
        ViewData["Section"] = "Bài nộp";
        var studentId = User.GetUserId();
        var courseOptions = await db.Teams.AsNoTracking().Where(item => item.Members.Any(member => member.StudentId == studentId))
            .Select(item => item.Semester).Distinct().OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name).ThenBy(item => item.CourseName)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName }).ToListAsync();
        var selectedSemesterId = semesterId ?? courseOptions.Select(item => (Guid?)item.Id).FirstOrDefault();
        ViewBag.Semesters = new SelectList(courseOptions, "Id", "Label", selectedSemesterId);
        ViewBag.SemesterId = selectedSemesterId;
        var team = await GetMyTeamAsync(selectedSemesterId);
        ViewBag.CanSubmit = team?.TopicId is not null && team.Semester.IsActive && !team.Semester.IsArchived;
        if (team is null)
            return View(Array.Empty<Submission>());
        ViewBag.CanComment = team.Semester.IsActive && !team.Semester.IsArchived;
        var items = await db.Submissions.AsNoTracking()
            .Include(item => item.Milestone)
            .Include(item => item.FeedbackBy)
            .Include(item => item.Comments).ThenInclude(item => item.Author)
            .Where(item => item.TeamId == team.Id)
            .OrderBy(item => item.Milestone.SortOrder)
            .ThenByDescending(item => item.VersionNumber)
            .ToListAsync();
        var now = DateTimeOffset.UtcNow;
        var milestones = await db.Milestones.AsNoTracking().Where(item => item.SemesterId == team.SemesterId)
            .OrderBy(item => item.SortOrder).ToListAsync();
        var makeupMilestoneIds = await db.SubmissionMakeupPermissions.AsNoTracking()
            .Where(item => item.StudentId == User.GetUserId() && item.OpensAt <= now && item.ClosesAt > now)
            .Select(item => item.MilestoneId).ToListAsync();
        var latestByMilestone = items.GroupBy(item => item.MilestoneId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(item => item.VersionNumber).First());
        ViewBag.MilestoneStatuses = milestones.Select(milestone =>
        {
            latestByMilestone.TryGetValue(milestone.Id, out var latest);
            var canSubmit = team.TopicId is not null && (milestone.DueAt >= now || makeupMilestoneIds.Contains(milestone.Id));
            var status = latest is null
                ? milestone.DueAt < now ? "Quá hạn" : "Chưa nộp"
                : latest.ReviewStatus == SubmissionReviewStatus.Accepted ? "Đã đạt"
                : latest.ReviewStatus == SubmissionReviewStatus.RevisionRequested ? "Yêu cầu nộp lại"
                : latest.IsLate ? "Nộp muộn · chờ duyệt" : "Đã nộp · chờ duyệt";
            return new StudentMilestoneStatus(milestone.Id, milestone.Title, latest?.EffectiveDeadlineAt ?? milestone.DueAt,
                latest?.VersionNumber, latest?.IsLate ?? false, latest?.FeedbackAt.HasValue ?? false, canSubmit, status);
        }).ToList();
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid? semesterId)
    {
        ViewData["Nav"] = "submissions";
        ViewData["Title"] = "Nộp bài";
        ViewData["Section"] = "Bài nộp";
        var team = await GetMyTeamAsync(semesterId, writableOnly: true);
        if (team?.TopicId is null)
        {
            TempData["Error"] = "Bạn cần thuộc một nhóm đã đăng ký đề tài trước khi nộp báo cáo.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        ViewBag.SemesterId = team.SemesterId;
        var now = DateTimeOffset.UtcNow;
        var permissions = await db.SubmissionMakeupPermissions.AsNoTracking()
            .Where(item => item.StudentId == User.GetUserId() && item.ClosesAt > now)
            .Select(item => item.MilestoneId).ToListAsync();
        ViewBag.Milestones = new SelectList(await db.Milestones.AsNoTracking()
            .Where(item => item.SemesterId == team.SemesterId && (item.DueAt >= now || permissions.Contains(item.Id)))
            .OrderBy(item => item.SortOrder).ToListAsync(), "Id", "Title");
        return View(new SubmissionCreateViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(51 * 1024 * 1024)]
    public async Task<IActionResult> Create(SubmissionCreateViewModel model, IFormFile? file, Guid? semesterId, CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "submissions";
        ViewData["Title"] = "Nộp bài";
        ViewData["Section"] = "Bài nộp";
        var team = await GetMyTeamAsync(semesterId, writableOnly: true);
        if (team is null)
        {
            ModelState.AddModelError(string.Empty, "Bạn cần thuộc một nhóm trước khi nộp bài.");
            await PopulateMilestonesAsync(team?.SemesterId, cancellationToken);
            return View(model);
        }
        ViewBag.SemesterId = team.SemesterId;
        var now = DateTimeOffset.UtcNow;
        var permissions = await db.SubmissionMakeupPermissions.AsNoTracking()
            .Where(item => item.StudentId == User.GetUserId() && item.ClosesAt > now)
            .Select(item => item.MilestoneId).ToListAsync();
        ViewBag.Milestones = new SelectList(await db.Milestones.AsNoTracking()
            .Where(item => item.SemesterId == team.SemesterId && (item.DueAt >= now || permissions.Contains(item.Id)))
            .OrderBy(item => item.SortOrder).ToListAsync(), "Id", "Title");
        if (team.TopicId is null)
        {
            ModelState.AddModelError(string.Empty, "Nhóm cần đăng ký đề tài trước khi nộp báo cáo.");
            return View(model);
        }
        var hasFile = file is { Length: > 0 };
        var hasLink = !string.IsNullOrWhiteSpace(model.RepositoryUrl)
            || !string.IsNullOrWhiteSpace(model.DriveUrl) || !string.IsNullOrWhiteSpace(model.DemoUrl);
        if (!hasFile && !hasLink)
            ModelState.AddModelError(string.Empty, "Đính kèm tệp hoặc nhập ít nhất một liên kết.");
        if (hasFile && file!.Length > 50 * 1024 * 1024)
            ModelState.AddModelError(string.Empty, "Tệp tối đa 50 MB.");
        else if (hasFile && (!IsAllowed(file!.FileName)
            || !await UploadedFileValidator.HasExpectedContentAsync(file, cancellationToken)))
            ModelState.AddModelError(string.Empty, "Tệp phải đúng định dạng PDF, DOCX, ZIP hoặc RAR.");
        ValidateWebLink(nameof(model.RepositoryUrl), model.RepositoryUrl);
        ValidateWebLink(nameof(model.DriveUrl), model.DriveUrl);
        ValidateWebLink(nameof(model.DemoUrl), model.DemoUrl);
        if (model.MilestoneId == Guid.Empty)
            ModelState.AddModelError(nameof(model.MilestoneId), "Vui lòng chọn mốc nộp bài.");
        if (!ModelState.IsValid)
            return View(model);

        var milestone = await db.Milestones.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == model.MilestoneId && item.SemesterId == team.SemesterId);
        if (milestone is null)
        {
            ModelState.AddModelError(nameof(model.MilestoneId), "Mốc nộp không thuộc học kỳ của nhóm.");
            return View(model);
        }

        var submittedAt = DateTimeOffset.UtcNow;
        var makeupPermission = submittedAt > milestone.DueAt
            ? await db.SubmissionMakeupPermissions.FirstOrDefaultAsync(item => item.MilestoneId == milestone.Id
                && item.StudentId == User.GetUserId() && item.OpensAt <= submittedAt && item.ClosesAt >= submittedAt, cancellationToken)
            : null;
        if (submittedAt > milestone.DueAt && makeupPermission is null)
        {
            ModelState.AddModelError(string.Empty, "Đã quá hạn nộp. Hãy liên hệ giảng viên để được mở quyền nộp bù có thời hạn.");
            return View(model);
        }

        var stored = hasFile ? $"{Guid.NewGuid():N}{Path.GetExtension(file!.FileName)}" : "";
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "submissions");
        if (hasFile) Directory.CreateDirectory(folder);
        var path = hasFile ? Path.Combine(folder, stored) : "";
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (!await db.Semesters.AnyAsync(item => item.Id == team.SemesterId && item.IsActive && !item.IsArchived, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                ModelState.AddModelError(string.Empty, "Đợt đã đóng; không thể nộp bài mới.");
                return View(model);
            }
            var latestVersion = await db.Submissions
                .Where(item => item.TeamId == team.Id && item.MilestoneId == model.MilestoneId)
                .Select(item => (int?)item.VersionNumber)
                .MaxAsync() ?? 0;
            if (hasFile)
                await using (var stream = System.IO.File.Create(path))
                    await file!.CopyToAsync(stream, cancellationToken);

            var submission = new Submission
            {
                Id = Guid.NewGuid(),
                TeamId = team.Id,
                MilestoneId = model.MilestoneId,
                SubmittedById = User.GetUserId(),
                OriginalFileName = hasFile ? Path.GetFileName(file!.FileName) : "Nộp qua liên kết",
                StoredFileName = stored,
                RepositoryUrl = (model.RepositoryUrl ?? "").Trim(),
                DriveUrl = (model.DriveUrl ?? "").Trim(),
                DemoUrl = (model.DemoUrl ?? "").Trim(),
                VersionNumber = latestVersion + 1,
                ReviewStatus = SubmissionReviewStatus.PendingReview,
                EffectiveDeadlineAt = makeupPermission?.ClosesAt ?? milestone.DueAt,
                IsLate = submittedAt > (makeupPermission?.ClosesAt ?? milestone.DueAt),
                LateSubmissionAuthorized = makeupPermission is not null,
                Note = model.Note.Trim(),
                SubmittedAt = submittedAt
            };
            db.Submissions.Add(submission);
            db.AddAuditLog(this, "Nộp phiên bản báo cáo đồ án", "Submission", submission.Id.ToString(),
                $"Nhóm={team.Name}; mốc={milestone.Title}; phiên bản={submission.VersionNumber}; nộp trễ={submission.IsLate}");
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["Status"] = $"Đã nộp phiên bản {latestVersion + 1}.";
        }
        catch (DbUpdateException)
        {
            if (path.Length > 0 && System.IO.File.Exists(path))
                System.IO.File.Delete(path);
            ModelState.AddModelError(string.Empty, "Không lưu được bài nộp. Hãy tải lại trang và thử lại.");
            return View(model);
        }
        catch
        {
            if (path.Length > 0 && System.IO.File.Exists(path))
                System.IO.File.Delete(path);
            throw;
        }
        return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });
    }

    public async Task<IActionResult> Download(Guid id)
    {
        var studentId = User.GetUserId();
        var item = await db.Submissions.AsNoTracking()
            .Include(row => row.Team).ThenInclude(team => team.Semester)
            .FirstOrDefaultAsync(row => row.Id == id && !row.Team.Semester.IsArchived
                && row.Team.Members.Any(member => member.StudentId == studentId));
        if (item is null)
            return NotFound();
        if (string.IsNullOrWhiteSpace(item.StoredFileName)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(item.StoredFileName));
        if (!System.IO.File.Exists(path))
            return NotFound();
        return PhysicalFile(path, "application/octet-stream", item.OriginalFileName);
    }

    private async Task<Team?> GetMyTeamAsync(Guid? semesterId, bool writableOnly = false)
    {
        var studentId = User.GetUserId();
        return await db.Teams.AsNoTracking().Include(item => item.Semester)
            .Where(item => (!semesterId.HasValue || item.SemesterId == semesterId.Value)
                && (!writableOnly || item.Semester.IsActive && !item.Semester.IsArchived)
                && item.Members.Any(member => member.StudentId == studentId))
            .OrderByDescending(item => item.Semester.AcademicYear).ThenByDescending(item => item.Semester.Name)
            .FirstOrDefaultAsync();
    }

    private async Task PopulateMilestonesAsync(Guid? semesterId, CancellationToken ct)
    {
        if (semesterId is not Guid id) return;
        var now = DateTimeOffset.UtcNow;
        var permissions = await db.SubmissionMakeupPermissions.AsNoTracking()
            .Where(item => item.StudentId == User.GetUserId() && item.ClosesAt > now)
            .Select(item => item.MilestoneId).ToListAsync(ct);
        ViewBag.Milestones = new SelectList(await db.Milestones.AsNoTracking()
            .Where(item => item.SemesterId == id && (item.DueAt >= now || permissions.Contains(item.Id)))
            .OrderBy(item => item.SortOrder).ToListAsync(ct), "Id", "Title");
        ViewBag.SemesterId = id;
    }

    private static bool IsAllowed(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".pdf" or ".docx" or ".zip" or ".rar";
    }

    private void ValidateWebLink(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
            ModelState.AddModelError(key, "Liên kết phải bắt đầu bằng https:// hoặc http://.");
    }
}
