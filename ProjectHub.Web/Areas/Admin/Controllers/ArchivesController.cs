using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class ArchivesController(AppDbContext db, UserManager<AppUser> users, IWebHostEnvironment environment)
    : DepartmentScopedAdminController(users)
{
    public async Task<IActionResult> Index(Guid? semesterId, string? search, CancellationToken ct)
    {
        ViewData["Nav"] = "archives";
        ViewData["Title"] = "Kho đồ án lưu trữ";
        ViewData["Section"] = "Kho lưu trữ";
        var department = await DepartmentScopeAsync();
        if (User.IsInRole("DepartmentHead") && string.IsNullOrWhiteSpace(department)) return Forbid();

        var semesters = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone && item.IsArchived
                && (department == null || item.Department == department))
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.CohortName + " · " + item.CourseName + " · " + item.Name })
            .ToListAsync(ct);
        var selectedId = semesterId.HasValue && semesters.Any(item => item.Id == semesterId)
            ? semesterId
            : null;
        ViewBag.Semesters = new SelectList(semesters, "Id", "Label", selectedId);
        ViewBag.SelectedSemesterId = selectedId;
        ViewBag.Search = search;

        var query = db.Teams.AsNoTracking().AsSplitQuery()
            .Include(team => team.Topic)
            .Include(team => team.Semester)
            .Include(team => team.Members).ThenInclude(member => member.Student)
            .Include(team => team.Submissions).ThenInclude(submission => submission.Milestone)
            .Where(team => team.TopicId != null && team.Semester.IsArchived
                && team.Semester.Kind == SemesterKind.Capstone
                && (department == null || team.Semester.Department == department)
                && (!selectedId.HasValue || team.SemesterId == selectedId.Value));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(team => team.Name.Contains(term)
                || team.Topic!.Title.Contains(term)
                || team.Members.Any(member => member.Student.FullName.Contains(term)
                    || member.Student.StudentCode!.Contains(term)));
        }

        var teams = await query.OrderByDescending(team => team.Semester.AcademicYear)
            .ThenBy(team => team.Topic!.Title).ThenBy(team => team.Name)
            .Take(501).ToListAsync(ct);
        var resultLimitReached = teams.Count > 500;
        teams = teams.Take(500).ToList();
        var rows = teams.Select(team => new ProjectArchiveTeamViewModel(
            team.Topic!.Id,
            team.Topic.IsArchivePublic,
            team.Semester.CohortName + " · " + team.Semester.CourseName + " · " + team.Semester.Name,
            team.Semester.AcademicYear,
            team.Semester.Department,
            team.Semester.Major,
            team.Name,
            team.Topic!.Title,
            team.Members.OrderBy(member => member.JoinedAt).Select(member => member.Student.FullName).ToList(),
            team.Submissions.OrderBy(submission => submission.Milestone.SortOrder)
                .ThenByDescending(submission => submission.VersionNumber)
                .Select(submission => new ProjectArchiveSubmissionViewModel(
                    submission.Id,
                    submission.Milestone.Title,
                    submission.VersionNumber,
                    submission.SubmittedAt,
                    submission.IsLate,
                    submission.OriginalFileName,
                    submission.Feedback))
                .ToList()))
            .ToList();
        ViewBag.ResultLimitReached = resultLimitReached;
        return View(rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPublic(Guid topicId, bool isPublic, CancellationToken ct)
    {
        var topic = await db.Topics.Include(item => item.Semester).FirstOrDefaultAsync(item => item.Id == topicId, ct);
        if (topic is null || !topic.Semester.IsArchived || !await CanAccessSemesterAsync(db, topic.SemesterId, ct)) return NotFound();
        topic.IsArchivePublic = isPublic;
        db.AddAuditLog(this, isPublic ? "Công khai tóm tắt đề tài lưu trữ" : "Ẩn đề tài khỏi kho tham khảo", "Topic", topic.Id.ToString(),
            $"Đề tài={topic.Title}; đợt={topic.Semester.Name}");
        await db.SaveChangesAsync(ct);
        TempData["Status"] = isPublic ? "Đề tài đã được công khai trong kho tham khảo." : "Đề tài đã ẩn khỏi kho tham khảo.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var submission = await db.Submissions.AsNoTracking()
            .Include(item => item.Team).ThenInclude(team => team.Semester)
            .Include(item => item.Milestone)
            .FirstOrDefaultAsync(item => item.Id == id && item.Team.Semester.IsArchived
                && item.Team.Semester.Kind == SemesterKind.Capstone, ct);
        if (submission is null || !await CanAccessSemesterAsync(db, submission.Team.SemesterId, ct))
            return NotFound();

        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions",
            Path.GetFileName(submission.StoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = User.GetUserId(),
            Action = "Tải báo cáo lưu trữ",
            EntityType = "Submission",
            EntityId = submission.Id.ToString(),
            Details = $"Đợt={submission.Team.Semester.Name}; mốc={submission.Milestone.Title}; phiên bản={submission.VersionNumber}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return PhysicalFile(path, "application/octet-stream", submission.OriginalFileName);
    }
}
