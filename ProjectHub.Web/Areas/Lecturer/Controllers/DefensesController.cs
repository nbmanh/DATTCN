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
public sealed class DefensesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(
        string? major,
        string? cohort,
        string? period,
        string? projectType,
        string? role,
        string? schedule,
        string? search,
        CancellationToken ct)
    {
        ViewData["Nav"] = "defenses";
        ViewData["Title"] = "Hội đồng & Lịch bảo vệ";
        ViewData["Section"] = "Hội đồng & Lịch bảo vệ";

        var lecturerId = User.GetUserId();

        // Find all teams where this lecturer is in the defense committee
        var allTeams = await db.Teams.AsNoTracking()
            .Include(t => t.Semester)
            .Include(t => t.Topic).ThenInclude(tp => tp!.Lecturer)
            .Include(t => t.Members).ThenInclude(m => m.Student).ThenInclude(s => s.StudentProfile)
            .Include(t => t.ReviewerAssignment).ThenInclude(r => r!.Reviewer)
            .Include(t => t.DefenseSession).ThenInclude(s => s!.Committee).ThenInclude(cm => cm.Lecturer)
            .Where(t => t.DefenseSession != null && t.DefenseSession.Committee.Any(cm => cm.LecturerId == lecturerId))
            .OrderBy(t => t.DefenseSession!.StartsAt)
            .ToListAsync(ct);

        ViewBag.Majors = allTeams.Select(t => string.IsNullOrWhiteSpace(t.Semester.Major) ? "Chung" : t.Semester.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allTeams.Select(t => string.IsNullOrWhiteSpace(t.Semester.CohortName) ? "Chung" : t.Semester.CohortName).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allTeams.Select(t => $"{t.Semester.AcademicYear} · {t.Semester.Name}").Distinct().OrderByDescending(x => x).ToList();
        ViewBag.ProjectTypes = allTeams.Select(t => string.IsNullOrWhiteSpace(t.Semester.CourseName) ? "Đồ án" : t.Semester.CourseName).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedProjectType = projectType;
        ViewBag.SelectedRole = role;
        ViewBag.SelectedSchedule = schedule;
        ViewBag.SelectedSearch = search;

        var filtered = allTeams.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(major))
            filtered = filtered.Where(t => (string.IsNullOrWhiteSpace(t.Semester.Major) ? "Chung" : t.Semester.Major).Equals(major.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(cohort))
            filtered = filtered.Where(t => (string.IsNullOrWhiteSpace(t.Semester.CohortName) ? "Chung" : t.Semester.CohortName).Equals(cohort.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(period))
            filtered = filtered.Where(t => $"{t.Semester.AcademicYear} · {t.Semester.Name}".Equals(period.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(projectType))
            filtered = filtered.Where(t => (string.IsNullOrWhiteSpace(t.Semester.CourseName) ? "Đồ án" : t.Semester.CourseName).Equals(projectType.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<CommitteeRole>(role, out var parsedRole))
            filtered = filtered.Where(t => t.DefenseSession!.Committee.Any(cm => cm.LecturerId == lecturerId && cm.Role == parsedRole));
        if (schedule == "upcoming")
            filtered = filtered.Where(t => t.DefenseSession!.EndsAt >= DateTimeOffset.UtcNow);
        else if (schedule == "past")
            filtered = filtered.Where(t => t.DefenseSession!.EndsAt < DateTimeOffset.UtcNow);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(t =>
                t.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (t.Topic?.Title?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)
                || (t.DefenseSession!.CouncilCode?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)
                || t.DefenseSession!.Room.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.Members.Any(m => m.Student.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (m.Student.StudentProfile?.StudentCode ?? m.Student.UserName ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var teams = filtered.ToList();

        var teamIds = teams.Select(t => t.Id).ToList();

        // Course class names
        var courseClasses = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.CourseClass)
            .Where(r => r.CourseClassId != null && db.TeamMembers.Any(tm => teamIds.Contains(tm.TeamId) && tm.StudentId == r.StudentId))
            .GroupBy(r => r.StudentId)
            .ToDictionaryAsync(g => g.Key, g => g.First().CourseClass?.Name ?? "Lớp đồ án", ct);

        // Evaluations count by this lecturer
        var gradedTeamIds = await db.Evaluations.AsNoTracking()
            .Where(e => e.LecturerId == lecturerId && e.Kind == EvaluationKind.DefenseCommittee && teamIds.Contains(e.TeamId))
            .Select(e => e.TeamId)
            .Distinct()
            .ToListAsync(ct);
        ViewBag.GradedTeamIds = gradedTeamIds;

        // Group into Council Cards by CouncilCode or Room + StartsAt
        var councilGroups = teams
            .GroupBy(t => string.IsNullOrWhiteSpace(t.DefenseSession!.CouncilCode)
                ? $"HĐ-{t.DefenseSession.Room}-{t.DefenseSession.StartsAt:ddMMyy-HHmm}"
                : t.DefenseSession.CouncilCode.Trim())
            .Select(group =>
            {
                var firstSession = group.First().DefenseSession!;
                var councilItem = new DefenseCouncilGroupItem
                {
                    CouncilCode = group.Key,
                    Room = firstSession.Room,
                    StartsAt = firstSession.StartsAt,
                    EndsAt = firstSession.EndsAt
                };

                // Lecturers in this council
                var distinctCommittee = group
                    .SelectMany(t => t.DefenseSession!.Committee)
                    .GroupBy(cm => cm.LecturerId)
                    .Select(cmGroup =>
                    {
                        var cmFirst = cmGroup.First();
                        return new CouncilLecturerItem
                        {
                            LecturerId = cmFirst.LecturerId,
                            FullName = cmFirst.Lecturer?.FullName ?? "Giảng viên",
                            Role = cmFirst.Role,
                            CurrentCouncilTeamsCount = group.Count()
                        };
                    })
                    .OrderBy(cm => cm.Role)
                    .ToList();

                councilItem.Committee = distinctCommittee;

                // Teams in this council
                foreach (var team in group)
                {
                    var advisorId = team.Topic?.LecturerId ?? Guid.Empty;
                    var advisorName = team.Topic?.Lecturer?.FullName ?? "Chưa có";
                    var revName = team.ReviewerAssignment?.Reviewer?.FullName;

                    var studentNames = team.Members.Select(m =>
                    {
                        courseClasses.TryGetValue(m.StudentId, out var cName);
                        var code = m.Student.StudentProfile?.StudentCode ?? m.Student.UserName ?? "";
                        return $"{m.Student.FullName} ({code}) - {cName ?? "Lớp chung"}";
                    }).ToList();

                    var firstClass = team.Members.Select(m => courseClasses.GetValueOrDefault(m.StudentId)).FirstOrDefault(c => !string.IsNullOrEmpty(c)) ?? "Lớp đồ án";

                    var hasConflict = distinctCommittee.Any(c => c.LecturerId == advisorId);
                    var isMyAdvisedTeam = advisorId == lecturerId;

                    councilItem.Teams.Add(new CouncilTeamItem
                    {
                        TeamId = team.Id,
                        TeamName = team.Name,
                        TopicTitle = team.Topic?.Title ?? "Chưa đăng ký",
                        CourseClassName = firstClass,
                        AdvisorId = advisorId,
                        AdvisorName = advisorName,
                        ReviewerName = revName ?? "Chưa phân công",
                        Students = studentNames,
                        HasConflictOfInterest = hasConflict,
                        ConflictLecturerName = isMyAdvisedTeam ? "Chính bạn (GVHD)" : (hasConflict ? advisorName : null),
                        Minutes = team.DefenseSession?.Minutes ?? ""
                    });
                }

                return councilItem;
            })
            .OrderBy(c => c.StartsAt)
            .ToList();

        return View(councilGroups);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMinutes(Guid teamId, string minutes, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var session = await db.DefenseSessions
            .Include(s => s.Committee)
            .FirstOrDefaultAsync(s => s.TeamId == teamId && s.Committee.Any(cm => cm.LecturerId == lecturerId), ct);

        if (session is null)
        {
            TempData["Error"] = "Bạn không thuộc hội đồng bảo vệ của nhóm này.";
            return RedirectToAction(nameof(Index));
        }

        session.Minutes = minutes?.Trim() ?? "";
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã lưu nhận xét và biên bản đánh giá của Hội đồng.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> PrintMinutes(Guid teamId, CancellationToken ct)
    {
        var team = await db.Teams.AsNoTracking()
            .Include(item => item.Topic).ThenInclude(item => item!.Lecturer)
            .Include(item => item.Semester)
            .Include(item => item.Members).ThenInclude(item => item.Student).ThenInclude(item => item.StudentProfile)
            .Include(item => item.DefenseSession).ThenInclude(item => item!.Committee).ThenInclude(item => item.Lecturer)
            .FirstOrDefaultAsync(item => item.Id == teamId, ct);

        if (team?.DefenseSession is null) return NotFound();

        var session = team.DefenseSession;
        var students = team.Members.OrderBy(m => m.Student.FullName).Select((m, index) => new DefenseStudentRow(
            index + 1,
            m.Student.StudentProfile?.StudentCode ?? m.Student.UserName ?? "Chưa có",
            m.Student.FullName)).ToList();

        var committee = session.Committee.OrderBy(m => m.Role).Select(m => new DefenseCommitteePerson(
            m.Lecturer.FullName,
            m.Role switch
            {
                CommitteeRole.Chair => "Chủ tịch hội đồng",
                CommitteeRole.Secretary => "Thư ký hội đồng",
                _ => "Ủy viên hội đồng"
            })).ToList();

        var model = new DefenseMinutesPage(
            team.Id,
            team.Semester.Name,
            team.Semester.AcademicYear,
            team.Name,
            team.Topic?.Title ?? "Chưa đăng ký đề tài",
            team.Topic?.Lecturer?.FullName ?? "Chưa phân công",
            session.StartsAt,
            session.EndsAt,
            session.Room,
            students,
            committee,
            session.Minutes);

        return View("~/Areas/Admin/Views/Defenses/PrintMinutes.cshtml", model);
    }
}
