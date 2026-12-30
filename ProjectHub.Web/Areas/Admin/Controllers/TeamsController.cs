using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class TeamsController(AppDbContext db, UserManager<AppUser> users) : DepartmentScopedAdminController(users)
{
    // GET /Admin/Teams?semesterId=...&courseClassId=...&hasTopicFilter=...
    public async Task<IActionResult> Index(
        Guid? semesterId,
        Guid? courseClassId,
        string? hasTopicFilter,
        CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "teams";
        ViewData["Title"] = "Nhóm đồ án";
        ViewData["Section"] = "Nhóm đồ án";

        var department = await DepartmentScopeAsync();

        // Load all semesters for filter dropdown
        var semesters = await db.Semesters.AsNoTracking()
            .Where(s => s.Kind == SemesterKind.Capstone
                && (s.CourseName.Contains("Đồ án chuyên ngành") || s.CourseName.Contains("Đồ án thực tập"))
                && (department == null || s.Department == department))
            .OrderByDescending(s => s.AcademicYear)
            .ThenByDescending(s => s.Name)
            .ThenBy(s => s.CourseName)
            .ThenBy(s => s.CohortName)
            .ToListAsync(cancellationToken);
        ViewBag.Semesters = semesters;
        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.SelectedCourseClassId = courseClassId;
        ViewBag.HasTopicFilter = hasTopicFilter;

        // Load course classes for the selected semester
        List<CourseClass> courseClasses = [];
        if (semesterId.HasValue)
        {
            courseClasses = await db.CourseClasses.AsNoTracking()
                .Where(c => c.SemesterId == semesterId.Value)
                .OrderBy(c => c.Name)
                .ToListAsync(cancellationToken);
        }
        ViewBag.CourseClasses = courseClasses;

        // Build team query
        var query = db.Teams.AsNoTracking()
            .Include(t => t.Semester)
            .Include(t => t.Topic)
            .Include(t => t.Leader)
            .Include(t => t.Members).ThenInclude(m => m.Student)
            .Include(t => t.ReviewerAssignment).ThenInclude(ra => ra!.Reviewer)
            .Where(t => t.Semester.Kind == SemesterKind.Capstone
                && (t.Semester.CourseName.Contains("Đồ án chuyên ngành") || t.Semester.CourseName.Contains("Đồ án thực tập")))
            .AsQueryable();

        if (department != null)
            query = query.Where(t => t.Semester.Department == department);

        if (semesterId.HasValue)
            query = query.Where(t => t.SemesterId == semesterId.Value);

        // Filter by course class via TeamMember → SemesterStudentRecord
        if (courseClassId.HasValue)
        {
            var studentIdsInClass = await db.SemesterStudentRecords.AsNoTracking()
                .Where(r => r.CourseClassId == courseClassId.Value)
                .Select(r => r.StudentId)
                .ToListAsync(cancellationToken);
            query = query.Where(t => t.Members.Any(m => studentIdsInClass.Contains(m.StudentId)));
        }

        if (hasTopicFilter == "yes")
            query = query.Where(t => t.TopicId != null);
        else if (hasTopicFilter == "no")
            query = query.Where(t => t.TopicId == null);

        var teams = await query
            .OrderByDescending(t => t.Semester.AcademicYear)
            .ThenByDescending(t => t.Semester.Name)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        // Map each team to its course class name via its leader's SemesterStudentRecord
        var teamLeaderIds = teams.Select(t => t.LeaderId).Distinct().ToList();
        var teamSemesterIds = teams.Select(t => t.SemesterId).Distinct().ToList();
        var leaderRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.CourseClass)
            .Where(r => teamLeaderIds.Contains(r.StudentId) && teamSemesterIds.Contains(r.SemesterId))
            .ToListAsync(cancellationToken);
        var leaderClassMap = leaderRecords
            .GroupBy(r => (r.StudentId, r.SemesterId))
            .ToDictionary(g => g.Key, g => g.FirstOrDefault()?.CourseClass?.Name ?? "—");

        ViewBag.LeaderClassMap = leaderClassMap;

        // Check which teams have submissions (cannot delete)
        var teamsWithSubmissions = await db.Submissions.AsNoTracking()
            .Where(s => teams.Select(t => t.Id).Contains(s.TeamId))
            .Select(s => s.TeamId)
            .Distinct()
            .ToListAsync(cancellationToken);
        ViewBag.TeamsWithSubmissions = teamsWithSubmissions;

        return View(teams);
    }

    // POST /Admin/Teams/Delete/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, Guid? semesterId, CancellationToken cancellationToken)
    {
        var team = await db.Teams
            .Include(t => t.Submissions)
            .Include(t => t.Members)
            .Include(t => t.Semester)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (team is null)
            return NotFound();
        if (!team.Semester.AllowsGroups()) return NotFound();

        if (team.TopicId is not null)
        {
            TempData["Error"] = "Không thể xóa nhóm đã chọn đề tài.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (team.Submissions.Count > 0)
        {
            TempData["Error"] = "Không thể xóa nhóm đã có bài nộp.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        db.Teams.Remove(team);
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = $"Đã xóa nhóm \"{team.Name}\".";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    // POST /Admin/Teams/Rename
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(Guid id, string name, Guid? semesterId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Tên nhóm không được để trống.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var team = await db.Teams.Include(t => t.Semester).FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (team is null) return NotFound();
        if (!team.Semester.AllowsGroups()) return NotFound();

        team.Name = name.Trim();
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = $"Đã đổi tên nhóm thành \"{team.Name}\".";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    // POST /Admin/Teams/RemoveMember
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(Guid teamId, Guid studentId, Guid? semesterId, CancellationToken cancellationToken)
    {
        var team = await db.Teams
            .Include(t => t.Members)
            .Include(t => t.Semester)
            .FirstOrDefaultAsync(t => t.Id == teamId, cancellationToken);

        if (team is null) return NotFound();
        if (!team.Semester.AllowsGroups()) return NotFound();

        if (team.TopicId is not null)
        {
            TempData["Error"] = "Không thể xóa thành viên khỏi nhóm đã chọn đề tài.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var member = team.Members.FirstOrDefault(m => m.StudentId == studentId);
        if (member is null)
        {
            TempData["Error"] = "Không tìm thấy thành viên trong nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (studentId == team.LeaderId && team.Members.Count > 1)
        {
            TempData["Error"] = "Không thể xóa nhóm trưởng khi nhóm còn thành viên khác. Hãy đổi nhóm trưởng trước.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        db.Remove(member);
        // If removing the only member, delete the team
        if (team.Members.Count == 1)
            db.Teams.Remove(team);

        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã xóa thành viên khỏi nhóm.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }
}
