using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class ArchivesController(AppDbContext db, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, string? search, CancellationToken ct)
    {
        ViewData["Nav"] = "lecturer-archives";
        ViewData["Title"] = "Kho đồ án lưu trữ";
        ViewData["Section"] = "Kho lưu trữ";
        var term = string.IsNullOrWhiteSpace(search) ? "" : search.Trim()[..Math.Min(100, search.Trim().Length)];
        var semesters = await db.Semesters.AsNoTracking().Where(item => item.Kind == SemesterKind.Capstone && item.IsArchived)
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.CohortName + " · " + item.CourseName + " · " + item.Name }).ToListAsync(ct);
        var selected = semesterId.HasValue && semesters.Any(item => item.Id == semesterId.Value) ? semesterId : null;
        ViewBag.Semesters = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(semesters, "Id", "Label", selected);
        ViewBag.Search = term;
        var query = db.Teams.AsNoTracking().AsSplitQuery().Include(team => team.Topic).Include(team => team.Semester)
            .Include(team => team.Members).ThenInclude(member => member.Student)
            .Include(team => team.Submissions).ThenInclude(submission => submission.Milestone)
            .Where(team => team.TopicId != null && team.Semester.IsArchived && team.Semester.Kind == SemesterKind.Capstone
                && (!selected.HasValue || team.SemesterId == selected.Value));
        if (term.Length > 0)
            query = query.Where(team => team.Name.Contains(term) || team.Topic!.Title.Contains(term)
                || team.Members.Any(member => member.Student.FullName.Contains(term)));
        var teams = await query.OrderByDescending(team => team.Semester.AcademicYear).ThenBy(team => team.Topic!.Title)
            .Take(501).ToListAsync(ct);
        ViewBag.ResultLimitReached = teams.Count > 500;
        var rows = teams.Take(500).Select(team => new ProjectArchiveTeamViewModel(
            team.Topic!.Id, team.Topic.IsArchivePublic,
            team.Semester.CohortName + " · " + team.Semester.CourseName + " · " + team.Semester.Name,
            team.Semester.AcademicYear, team.Semester.Department, team.Semester.Major, team.Name, team.Topic.Title,
            team.Members.OrderBy(member => member.JoinedAt).Select(member => member.Student.FullName).ToList(),
            team.Submissions.OrderBy(submission => submission.Milestone.SortOrder).ThenByDescending(submission => submission.VersionNumber)
                .Select(submission => new ProjectArchiveSubmissionViewModel(submission.Id, submission.Milestone.Title,
                    submission.VersionNumber, submission.SubmittedAt, submission.IsLate, submission.OriginalFileName, submission.Feedback)).ToList())).ToList();
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var submission = await db.Submissions.AsNoTracking().Include(item => item.Team).ThenInclude(team => team.Semester)
            .Include(item => item.Milestone).FirstOrDefaultAsync(item => item.Id == id
                && item.Team.Semester.IsArchived && item.Team.Semester.Kind == SemesterKind.Capstone, ct);
        if (submission is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(submission.StoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Giảng viên tải báo cáo lưu trữ",
            EntityType = "Submission", EntityId = submission.Id.ToString(),
            Details = $"Đợt={submission.Team.Semester.Name}; mốc={submission.Milestone.Title}; phiên bản={submission.VersionNumber}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return PhysicalFile(path, "application/octet-stream", Path.GetFileName(submission.OriginalFileName));
    }
}
