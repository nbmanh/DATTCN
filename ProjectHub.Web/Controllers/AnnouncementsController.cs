using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class AnnouncementsController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    private Guid UserId => User.GetUserId();
    private bool InstitutionManager => User.IsInRole("Admin") || User.IsInRole("TrainingManager");

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Thông báo";
        ViewData["Section"] = "Thông báo";
        ViewData["Nav"] = "announcements";

        var departmentHead = User.IsInRole("DepartmentHead") && !InstitutionManager;
        var lecturer = User.IsInRole("Lecturer") && !InstitutionManager && !departmentHead;
        var student = User.IsInRole("Student");
        var semesters = db.Semesters.AsNoTracking();
        if (departmentHead)
        {
            var account = await users.GetUserAsync(User);
            var department = account?.Department.Trim();
            semesters = semesters.Where(item => !string.IsNullOrWhiteSpace(department) && item.Department == department);
        }
        else if (lecturer)
        {
            semesters = semesters.Where(item => item.LecturerId == UserId || item.Topics.Any(topic => topic.LecturerId == UserId));
        }
        else if (!InstitutionManager)
        {
            semesters = semesters.Where(_ => false);
        }

        var availableSemesters = await semesters.OrderByDescending(item => item.AcademicYear)
            .ThenBy(item => item.Name).ToListAsync(ct);
        var semesterIds = availableSemesters.Select(item => item.Id).ToArray();
        var availableTeams = db.Teams.AsNoTracking().Where(team =>
            InstitutionManager || semesterIds.Contains(team.SemesterId));
        ViewBag.Teams = await availableTeams.OrderBy(team => team.Semester.Name).ThenBy(team => team.Name)
            .Select(team => new SelectListItem(team.Semester.Name + " · " + team.Name, team.Id.ToString())).ToListAsync(ct);

        IQueryable<Announcement> query = db.Announcements;
        if (departmentHead)
        {
            query = query.Where(item => item.SemesterId == null && item.TeamId == null
                || (item.SemesterId != null && semesterIds.Contains(item.SemesterId.Value))
                || (item.TeamId != null && db.Teams.Any(team => team.Id == item.TeamId && semesterIds.Contains(team.SemesterId))));
        }
        else if (lecturer)
        {
            query = query.Where(item => item.AuthorId == UserId
                || item.SemesterId == null && item.TeamId == null
                || (item.SemesterId != null && semesterIds.Contains(item.SemesterId.Value))
                || (item.TeamId != null && db.Teams.Any(team => team.Id == item.TeamId && semesterIds.Contains(team.SemesterId))));
        }
        else if (student)
        {
            var studentSemesterIds = await db.SemesterStudentRecords.Where(item => item.StudentId == UserId)
                .Select(item => item.SemesterId).ToListAsync(ct);
            var studentTeamIds = await db.TeamMembers.Where(item => item.StudentId == UserId)
                .Select(item => item.TeamId).ToListAsync(ct);
            query = query.Where(item => item.SemesterId == null && item.TeamId == null
                || (item.SemesterId != null && studentSemesterIds.Contains(item.SemesterId.Value))
                || (item.TeamId != null && studentTeamIds.Contains(item.TeamId.Value)));
        }
        else if (!InstitutionManager)
        {
            query = query.Where(item => item.SemesterId == null && item.TeamId == null);
        }

        ViewBag.CanCreate = InstitutionManager
            || departmentHead && availableSemesters.Count > 0
            || lecturer && availableSemesters.Count > 0;
        ViewBag.RequireContext = !InstitutionManager;
        ViewBag.AllowGlobal = InstitutionManager;
        ViewBag.Semesters = availableSemesters;
        var items = await query.OrderByDescending(item => item.CreatedAt).Take(200).ToListAsync(ct);

        var authorIds = items.Select(item => item.AuthorId).Distinct().ToList();
        var authors = await db.Users.Where(u => authorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var itemSemesterIds = items.Where(i => i.SemesterId.HasValue).Select(i => i.SemesterId!.Value).Distinct().ToList();
        var itemSemesters = await db.Semesters.Where(s => itemSemesterIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var itemTeamIds = items.Where(i => i.TeamId.HasValue).Select(i => i.TeamId!.Value).Distinct().ToList();
        var itemTeams = await db.Teams.Where(t => itemTeamIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, ct);

        ViewBag.Authors = authors;
        ViewBag.SemesterMap = itemSemesters;
        ViewBag.TeamMap = itemTeams;

        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string title, string body, string? scopeKey, CancellationToken ct)
    {
        var departmentHead = User.IsInRole("DepartmentHead") && !InstitutionManager;
        var lecturer = User.IsInRole("Lecturer") && !InstitutionManager && !departmentHead;
        if (!InstitutionManager && !departmentHead && !lecturer) return Forbid();
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 220
            || string.IsNullOrWhiteSpace(body) || body.Trim().Length > 4000)
        {
            TempData["Error"] = "Nhập tiêu đề và nội dung (tối đa 4.000 ký tự).";
            return RedirectToAction(nameof(Index));
        }

        Guid? semesterId = null;
        Guid? teamId = null;
        var validScope = InstitutionManager && scopeKey == "all";
        if (!string.IsNullOrWhiteSpace(scopeKey) && scopeKey != "all")
        {
            var parts = scopeKey.Split(':', 2);
            if (parts.Length == 2 && Guid.TryParse(parts[1], out var contextId))
            {
                if (parts[0] == "S") { semesterId = contextId; validScope = true; }
                else if (parts[0] == "T") { teamId = contextId; validScope = true; }
            }
        }
        if (!validScope)
        {
            TempData["Error"] = "Chọn phạm vi thông báo hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        Semester? semester = null;
        Team? team = null;
        if (semesterId.HasValue)
            semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId.Value, ct);
        if (teamId.HasValue)
            team = await db.Teams.Include(item => item.Semester).Include(item => item.Topic)
                .FirstOrDefaultAsync(item => item.Id == teamId.Value, ct);
        if (semesterId.HasValue && semester is null || teamId.HasValue && team is null)
        {
            TempData["Error"] = "Không tìm thấy đợt hoặc nhóm đã chọn.";
            return RedirectToAction(nameof(Index));
        }

        var contextSemester = team?.Semester ?? semester;
        if ((departmentHead || lecturer) && contextSemester is null)
        {
            TempData["Error"] = "Chọn đợt hoặc nhóm trong phạm vi được phân công.";
            return RedirectToAction(nameof(Index));
        }
        if (departmentHead)
        {
            var account = await users.GetUserAsync(User);
            if (string.IsNullOrWhiteSpace(account?.Department)
                || !string.Equals(account.Department.Trim(), contextSemester!.Department.Trim(), StringComparison.OrdinalIgnoreCase))
                return Forbid();
        }
        if (lecturer && contextSemester is not null)
        {
            var canAccess = contextSemester.LecturerId == UserId
                || team?.Topic?.LecturerId == UserId
                || await db.Topics.AnyAsync(topic => topic.SemesterId == contextSemester.Id && topic.LecturerId == UserId, ct)
                || team is not null && await db.ReviewerAssignments.AnyAsync(item => item.TeamId == team.Id && item.ReviewerId == UserId, ct);
            if (!canAccess) return Forbid();
        }

        var announcement = new Announcement
        {
            Id = Guid.NewGuid(), AuthorId = UserId, SemesterId = contextSemester?.Id, TeamId = team?.Id,
            Title = title.Trim(), Body = body.Trim(), CreatedAt = DateTimeOffset.UtcNow
        };
        db.Announcements.Add(announcement);

        var recipients = new HashSet<Guid>();
        if (contextSemester is null && InstitutionManager)
        {
            recipients.UnionWith(await db.Users.Where(item => item.IsActive).Select(item => item.Id).ToListAsync(ct));
        }
        else if (team is not null)
        {
            recipients.UnionWith(await db.TeamMembers.Where(item => item.TeamId == team.Id)
                .Select(item => item.StudentId).ToListAsync(ct));
            if (team.Topic is not null) recipients.Add(team.Topic.LecturerId);
            var reviewerId = await db.ReviewerAssignments.Where(item => item.TeamId == team.Id)
                .Select(item => (Guid?)item.ReviewerId).FirstOrDefaultAsync(ct);
            if (reviewerId.HasValue) recipients.Add(reviewerId.Value);
            recipients.UnionWith(await db.DefenseCommitteeMembers.Where(item => item.DefenseSession.TeamId == team.Id)
                .Select(item => item.LecturerId).ToListAsync(ct));
        }
        else if (contextSemester is not null)
        {
            recipients.UnionWith(await db.SemesterStudentRecords.Where(item => item.SemesterId == contextSemester.Id)
                .Select(item => item.StudentId).ToListAsync(ct));
            recipients.UnionWith(await db.TeamMembers.Where(item => item.SemesterId == contextSemester.Id)
                .Select(item => item.StudentId).ToListAsync(ct));
            if (contextSemester.LecturerId.HasValue) recipients.Add(contextSemester.LecturerId.Value);
            recipients.UnionWith(await db.Topics.Where(item => item.SemesterId == contextSemester.Id)
                .Select(item => item.LecturerId).Distinct().ToListAsync(ct));
            recipients.UnionWith(await db.InternshipPlacements.Where(item => item.SemesterId == contextSemester.Id)
                .SelectMany(item => new Guid?[] { item.FacultyAdvisorId, item.CompanyMentorId })
                .Where(item => item.HasValue).Select(item => item!.Value).ToListAsync(ct));
            if (departmentHead)
                recipients.UnionWith(await db.Users.Where(item => item.IsActive && item.Department == contextSemester.Department)
                    .Select(item => item.Id).ToListAsync(ct));
        }

        foreach (var recipient in recipients.Distinct())
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = recipient, SemesterId = contextSemester?.Id,
                Title = announcement.Title, Body = announcement.Body, Link = "/Announcements",
                CreatedAt = announcement.CreatedAt
            });
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã phát hành thông báo.";
        return RedirectToAction(nameof(Index));
    }
}
