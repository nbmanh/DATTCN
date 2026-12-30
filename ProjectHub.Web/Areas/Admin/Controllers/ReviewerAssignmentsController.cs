using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class ReviewerAssignmentsController(AppDbContext db, UserManager<AppUser> userManager) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage();
        var department = await CurrentDepartmentAsync();

        // All active capstone semesters
        var semestersQuery = db.Semesters.AsNoTracking()
            .Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone && (department == null || item.Department == department))
            .OrderByDescending(x => x.RegistrationClosesAt);

        var activeSemesters = await semestersQuery.ToListAsync(cancellationToken);
        ViewBag.Semesters = activeSemesters;

        var semester = semesterId.HasValue
            ? activeSemesters.FirstOrDefault(s => s.Id == semesterId.Value)
            : activeSemesters.FirstOrDefault();

        if (semester is null)
        {
            ViewBag.SelectedSemester = null;
            ViewBag.Workloads = new List<LecturerReviewerWorkloadItem>();
            return View(Array.Empty<ReviewerAssignmentRow>());
        }

        ViewBag.SelectedSemester = semester;

        var lecturers = (await userManager.GetUsersInRoleAsync("Lecturer"))
            .Where(item => item.IsActive && (department is null || item.Department == department))
            .OrderBy(item => item.FullName)
            .ToList();

        var lecturerOptions = lecturers
            .Select(item => new LecturerOption(item.Id, item.FullName))
            .ToList();

        var teams = await db.Teams.AsNoTracking()
            .Include(item => item.Topic).ThenInclude(tp => tp!.Lecturer)
            .Include(item => item.Leader)
            .Include(item => item.Members).ThenInclude(m => m.Student)
            .Include(item => item.ReviewerAssignment).ThenInclude(item => item!.Reviewer)
            .Where(item => item.SemesterId == semester.Id && item.Topic != null)
            .OrderBy(item => item.Topic!.Title)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);

        var teamIds = teams.Select(t => t.Id).ToList();

        // Course class names
        var courseClasses = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.CourseClass)
            .Where(r => r.SemesterId == semester.Id && r.CourseClassId != null && db.TeamMembers.Any(tm => teamIds.Contains(tm.TeamId) && tm.StudentId == r.StudentId))
            .GroupBy(r => r.StudentId)
            .ToDictionaryAsync(g => g.Key, g => g.First().CourseClass?.Name ?? "Lớp đồ án", cancellationToken);

        // Compute Workloads
        var reviewCounts = await db.ReviewerAssignments.AsNoTracking()
            .Where(r => r.Team.SemesterId == semester.Id)
            .GroupBy(r => r.ReviewerId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

        var advisorCounts = await db.Teams.AsNoTracking()
            .Where(t => t.SemesterId == semester.Id && t.Topic != null)
            .GroupBy(t => t.Topic!.LecturerId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

        var committeeCounts = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(cm => cm.DefenseSession.SemesterId == semester.Id)
            .GroupBy(cm => cm.LecturerId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

        var workloads = lecturers.Select(l =>
        {
            var rCount = reviewCounts.GetValueOrDefault(l.Id, 0);
            var aCount = advisorCounts.GetValueOrDefault(l.Id, 0);
            var cCount = committeeCounts.GetValueOrDefault(l.Id, 0);
            return new LecturerReviewerWorkloadItem(
                l.Id,
                l.FullName,
                l.ResearchAreas,
                rCount,
                aCount,
                cCount,
                rCount > 8);
        }).OrderByDescending(w => w.ReviewerCount).ThenBy(w => w.FullName).ToList();

        ViewBag.Workloads = workloads;

        var rows = teams.Select(team =>
        {
            var studentNames = team.Members.Select(m =>
            {
                courseClasses.TryGetValue(m.StudentId, out var cName);
                var code = m.Student?.UserName ?? "";
                return $"{m.Student?.FullName ?? "Sinh viên"} ({code})";
            }).ToList();

            var firstClass = team.Members.Select(m => courseClasses.GetValueOrDefault(m.StudentId)).FirstOrDefault(c => !string.IsNullOrEmpty(c)) ?? "Lớp đồ án";

            return new ReviewerAssignmentRow(
                team.Id,
                team.Name,
                team.Topic!.Title,
                team.Topic.Lecturer?.FullName ?? "Chưa có",
                team.ReviewerAssignment?.ReviewerId,
                team.ReviewerAssignment?.Reviewer?.FullName,
                lecturerOptions.Where(lecturer => lecturer.Id != team.Topic.LecturerId).ToList(),
                firstClass,
                studentNames);
        }).ToList();

        return View(rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetReviewer(Guid teamId, Guid? reviewerId, Guid? semesterId, CancellationToken cancellationToken)
    {
        var team = await db.Teams.Include(item => item.Topic)
            .FirstOrDefaultAsync(item => item.Id == teamId, cancellationToken);
        if (team?.Topic is null)
            return NotFound();
        var department = await CurrentDepartmentAsync();
        if (department is not null && !await db.Semesters.AnyAsync(x => x.Id == team.SemesterId && x.Department == department, cancellationToken)) return NotFound();
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == team.SemesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Không thể đổi phản biện cho đợt đã khóa.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var assignment = await db.ReviewerAssignments.FirstOrDefaultAsync(item => item.TeamId == teamId, cancellationToken);
        if (await db.Evaluations.AnyAsync(item => item.TeamId == teamId && item.Kind == EvaluationKind.Reviewer, cancellationToken))
        {
            TempData["Error"] = "Không thể đổi người phản biện sau khi đã có phiếu chấm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (reviewerId is null)
        {
            if (assignment is not null)
            {
                db.ReviewerAssignments.Remove(assignment);
                db.AddAuditLog(this, "Gỡ giảng viên phản biện", "Team", teamId.ToString(), $"Nhóm={team.Name}");
                await db.SaveChangesAsync(cancellationToken);
            }
            TempData["Status"] = "Đã gỡ phân công phản biện.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var reviewer = await userManager.FindByIdAsync(reviewerId.Value.ToString());
        if (reviewer is null || !reviewer.IsActive || (department is not null && reviewer.Department != department) || team.Topic.LecturerId == reviewer.Id ||
            !await userManager.IsInRoleAsync(reviewer, "Lecturer"))
        {
            TempData["Error"] = "Người phản biện phải là giảng viên đang hoạt động trong phạm vi được quản lý và khác giảng viên hướng dẫn.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (assignment is null)
        {
            db.ReviewerAssignments.Add(new ReviewerAssignment
            {
                Id = Guid.NewGuid(),
                TeamId = teamId,
                ReviewerId = reviewer.Id,
                AssignedById = User.GetUserId(),
                AssignedAt = DateTimeOffset.UtcNow
            });
        }
        else
        {
            assignment.ReviewerId = reviewer.Id;
            assignment.AssignedById = User.GetUserId();
            assignment.AssignedAt = DateTimeOffset.UtcNow;
        }

        db.AddAuditLog(this, "Phân công giảng viên phản biện", "Team", teamId.ToString(),
            $"Nhóm={team.Name}; giảng viên={reviewer.FullName}");
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã phân công {reviewer.FullName} phản biện nhóm {team.Name}.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoAssign(Guid? semesterId, CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync();
        var semester = semesterId.HasValue
            ? await db.Semesters.FirstOrDefaultAsync(x => x.Id == semesterId.Value && (department == null || x.Department == department), ct)
            : await db.Semesters.Where(x => x.IsActive && !x.IsArchived && x.Kind == SemesterKind.Capstone && (department == null || x.Department == department)).OrderByDescending(x => x.RegistrationClosesAt).FirstOrDefaultAsync(ct);

        if (semester is null) { TempData["Error"] = "Chưa có đợt đồ án hoạt động."; return RedirectToAction(nameof(Index)); }
        var lecturers = (await userManager.GetUsersInRoleAsync("Lecturer"))
            .Where(x => x.IsActive && (department is null || x.Department == department)).ToList();
        var teams = await db.Teams.Include(x => x.Topic).Include(x => x.ReviewerAssignment).Where(x => x.SemesterId == semester.Id && x.TopicId != null).ToListAsync(ct);
        var loads = await db.ReviewerAssignments.Where(x => x.Team.SemesterId == semester.Id).GroupBy(x => x.ReviewerId).ToDictionaryAsync(x => x.Key, x => x.Count(), ct);
        var assigned = 0;
        foreach (var team in teams.Where(x => x.ReviewerAssignment is null && x.Topic is not null))
        {
            var topic = team.Topic!;
            var choices = lecturers.Where(x => x.Id != topic.LecturerId)
                .OrderBy(x => ResearchFit(x.ResearchAreas, topic.Field, topic.Title))
                .ThenBy(x => loads.GetValueOrDefault(x.Id)).ThenBy(x => x.FullName, StringComparer.Ordinal).ToList();
            var reviewer = choices.FirstOrDefault();
            if (reviewer is null) continue;
            db.ReviewerAssignments.Add(new ReviewerAssignment { Id = Guid.NewGuid(), TeamId = team.Id, ReviewerId = reviewer.Id, AssignedById = User.GetUserId(), AssignedAt = DateTimeOffset.UtcNow });
            loads[reviewer.Id] = loads.GetValueOrDefault(reviewer.Id) + 1;
            assigned++;
        }
        db.AddAuditLog(this, "Tự phân công giảng viên phản biện", "Semester", semester.Id.ToString(), $"Số nhóm={assigned}");
        await db.SaveChangesAsync(ct);
        TempData[assigned > 0 ? "Status" : "Error"] = assigned > 0 ? $"Đã tự phân công {assigned} nhóm phản biện cho đợt {semester.Name}." : "Không có nhóm cần phân công hoặc không còn giảng viên đủ điều kiện.";
        return RedirectToAction(nameof(Index), new { semesterId = semester.Id });
    }

    private static int ResearchFit(string researchAreas, string field, string title)
    {
        var terms = (field + " " + title).Split([' ', ',', ';', '/', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matches = researchAreas.Split([' ', ',', ';', '/', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Count(terms.Contains);
        return matches == 0 ? 1 : 0;
    }

    private async Task<string?> CurrentDepartmentAsync()
    {
        if (!User.IsInRole("DepartmentHead")) return null;
        var user = await userManager.GetUserAsync(User);
        return user?.Department.Trim() ?? "";
    }

    private void SetPage()
    {
        ViewData["Nav"] = "reviewers";
        ViewData["Title"] = "Phân công phản biện";
        ViewData["Section"] = "Phân công phản biện";
    }
}
