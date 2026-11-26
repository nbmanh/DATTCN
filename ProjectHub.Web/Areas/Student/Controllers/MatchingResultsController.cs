using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class MatchingResultsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken ct)
    {
        ViewData["Title"] = "Kết quả ghép";
        ViewData["Section"] = "Kết quả ghép";
        ViewData["Nav"] = "matching-results";
        var studentId = User.GetUserId();
        var student = await db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == studentId, ct);
        if (student is null) return NotFound();

        var semesters = await db.Semesters.AsNoTracking().Where(item => item.Kind == SemesterKind.Capstone)
            .OrderByDescending(item => item.IsActive).ThenByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .ToListAsync(ct);
        var semesterIds = semesters.Select(item => item.Id).ToArray();
        var roster = await db.SemesterStudentRecords.AsNoTracking()
            .Where(item => semesterIds.Contains(item.SemesterId))
            .Select(item => new { item.SemesterId, item.StudentId }).ToListAsync(ct);
        var teamSemesterIds = await db.TeamMembers.AsNoTracking()
            .Where(item => item.StudentId == studentId).Select(item => item.SemesterId).Distinct().ToListAsync(ct);
        var publishedAssignmentSemesterIds = await db.MatchingAssignments.AsNoTracking()
            .Where(item => item.StudentId == studentId && item.MatchingRun.IsPublished)
            .Select(item => item.MatchingRun.SemesterId).Distinct().ToListAsync(ct);
        var relatedSemesterIds = teamSemesterIds.Concat(publishedAssignmentSemesterIds).ToHashSet();

        var eligibleSemesters = semesters.Where(semester =>
        {
            var semesterRoster = roster.Where(item => item.SemesterId == semester.Id).ToList();
            if (semesterRoster.Count > 0) return semesterRoster.Any(item => item.StudentId == studentId);
            var meetsRequirements = student.IsActive
                && (!semester.MinimumGpa.HasValue || student.GPA >= semester.MinimumGpa)
                && (!semester.MinimumCredits.HasValue || student.CompletedCredits >= semester.MinimumCredits)
                && (string.IsNullOrWhiteSpace(semester.Department) || student.Department == semester.Department)
                && (string.IsNullOrWhiteSpace(semester.Major) || student.Major == semester.Major);
            return meetsRequirements && (semester.IsActive || relatedSemesterIds.Contains(semester.Id));
        }).Where(semester => !semesterId.HasValue || semester.Id == semesterId.Value).ToList();
        var selectedSemesterId = semesterId ?? eligibleSemesters.FirstOrDefault(item => item.IsActive)?.Id;
        ViewBag.Semesters = new SelectList(eligibleSemesters.Select(item => new
        {
            item.Id, Label = $"{item.AcademicYear} · {item.Name} · {item.CourseName} · {item.CohortName}"
        }), "Id", "Label", selectedSemesterId);

        var eligibleSemesterIds = eligibleSemesters.Select(item => item.Id).ToArray();
        var publishedRuns = await db.MatchingRuns.AsNoTracking()
            .Where(run => run.IsPublished && eligibleSemesterIds.Contains(run.SemesterId))
            .Select(run => new { run.Id, run.SemesterId, run.CreatedAt, run.Summary })
            .ToListAsync(ct);
        var latestRuns = publishedRuns.GroupBy(run => run.SemesterId)
            .Select(group => group.OrderByDescending(run => run.CreatedAt).ThenByDescending(run => run.Id).First())
            .ToDictionary(run => run.SemesterId);
        var latestRunIds = latestRuns.Values.Select(run => run.Id).ToArray();
        var assignments = await db.MatchingAssignments.AsNoTracking()
            .Where(item => item.StudentId == studentId && latestRunIds.Contains(item.MatchingRunId))
            .Select(item => new { item.Id, item.MatchingRun.SemesterId, item.Topic.Title, item.PreferenceRank, item.StudentConfirmed })
            .ToListAsync(ct);
        var assignmentsBySemester = assignments.ToDictionary(item => item.SemesterId);

        var rows = eligibleSemesters.Select(semester =>
        {
            latestRuns.TryGetValue(semester.Id, out var run);
            assignmentsBySemester.TryGetValue(semester.Id, out var assignment);
            return new StudentMatchingResultViewModel(
                semester.Id, semester.Name, semester.AcademicYear, semester.IsActive, semester.IsArchived,
                run?.Id, run?.CreatedAt, run?.Summary,
                assignment?.Id, assignment?.Title, assignment?.PreferenceRank, assignment?.StudentConfirmed ?? false);
        }).ToList();
        return View(rows);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var item = await db.MatchingAssignments.Include(x => x.MatchingRun)
            .FirstOrDefaultAsync(x => x.Id == id && x.StudentId == User.GetUserId() && x.MatchingRun.IsPublished, ct);
        if (item is null) return NotFound();
        if (!await db.Semesters.AnyAsync(x => x.Id == item.MatchingRun.SemesterId && x.IsActive && !x.IsArchived, ct))
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; kết quả chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        var publishedRuns = await db.MatchingRuns.AsNoTracking()
            .Where(run => run.IsPublished && run.SemesterId == item.MatchingRun.SemesterId)
            .Select(run => new { run.Id, run.CreatedAt }).ToListAsync(ct);
        var latestRunId = publishedRuns.OrderByDescending(run => run.CreatedAt)
            .ThenByDescending(run => run.Id).Select(run => (Guid?)run.Id).FirstOrDefault();
        if (item.MatchingRunId != latestRunId) return NotFound();
        if (!item.StudentConfirmed)
        {
            item.StudentConfirmed = true;
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = item.MatchingRun.RunById, SemesterId = item.MatchingRun.SemesterId,
                Title = "Sinh viên đã xác nhận kết quả ghép", Body = "Một sinh viên đã xác nhận đề tài được phân công.",
                Link = $"/Admin/Matching?semesterId={item.MatchingRun.SemesterId}", CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã xác nhận kết quả ghép.";
        return RedirectToAction(nameof(Index));
    }
}
