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
public sealed class TeamsController(AppDbContext db, SemesterEligibilityService eligibility) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage("Nhóm của tôi");
        var studentId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;
        var semesters = await db.Semesters.AsNoTracking().Where(item => item.Kind == SemesterKind.Capstone
                && ((item.IsActive && !item.IsArchived)
                    || db.TeamMembers.Any(member => member.SemesterId == item.Id && member.StudentId == studentId)
                    || db.SemesterStudentRecords.Any(record => record.SemesterId == item.Id && record.StudentId == studentId)))
            .OrderByDescending(item => item.RegistrationClosesAt).ThenBy(item => item.CohortName).ThenBy(item => item.CourseName).ToListAsync(cancellationToken);
        if (semesters.Count == 0)
            return View("NoSemester");
        var semesterIds = semesters.Select(item => item.Id).ToArray();
        var memberSemesterId = await db.TeamMembers.AsNoTracking().Where(item => item.StudentId == studentId && semesterIds.Contains(item.SemesterId))
            .OrderByDescending(item => item.JoinedAt).Select(item => (Guid?)item.SemesterId).FirstOrDefaultAsync(cancellationToken);
        var selectedSemester = semesters.FirstOrDefault(item => item.Id == semesterId)
            ?? semesters.FirstOrDefault(item => item.Id == memberSemesterId)
            ?? semesters[0];
        ViewBag.Semesters = new SelectList(semesters.Select(item => new
        {
            item.Id,
            Label = $"{item.CohortName} · {item.CourseName} · {item.Name} · {item.AcademicYear}"
        }), "Id", "Label", selectedSemester.Id);
        ViewBag.SelectedSemester = selectedSemester;
        ViewBag.CanManage = selectedSemester.IsActive && !selectedSemester.IsArchived
            && selectedSemester.RegistrationOpensAt <= now && selectedSemester.RegistrationClosesAt >= now
            && await eligibility.IsEligibleAsync(studentId, selectedSemester, cancellationToken);
        var team = await db.Teams
            .Include(item => item.Topic)
            .Include(item => item.Semester)
            .Include(item => item.Leader)
            .Include(item => item.Members).ThenInclude(item => item.Student)
            .Where(item => item.SemesterId == selectedSemester.Id && item.Semester.Kind == SemesterKind.Capstone
                && item.Members.Any(member => member.StudentId == studentId))
            .OrderBy(item => item.Semester.CohortName).ThenBy(item => item.Semester.CourseName)
            .FirstOrDefaultAsync(cancellationToken);
        return View(team);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        SetPage("Tạo nhóm");
        await PopulateCoursesAsync(cancellationToken);
        return View(new TeamFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TeamFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage("Tạo nhóm");
        var now = DateTimeOffset.UtcNow;
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == model.SemesterId && item.IsActive && !item.IsArchived
            && item.Kind == SemesterKind.Capstone && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now, cancellationToken);
        if (semester is null)
            ModelState.AddModelError(nameof(model.SemesterId), "Hãy chọn đợt đồ án đang trong thời gian đăng ký.");
        var studentId = User.GetUserId();
        if (semester is not null && !await eligibility.IsEligibleAsync(studentId, semester, cancellationToken))
            ModelState.AddModelError(string.Empty, "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách sinh viên của đợt này.");
        if (!ModelState.IsValid)
        {
            await PopulateCoursesAsync(cancellationToken);
            return View(model);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (await db.TeamMembers.AnyAsync(item => item.StudentId == studentId && item.SemesterId == semester!.Id, cancellationToken))
            {
                ModelState.AddModelError(string.Empty, "Bạn đã thuộc một nhóm trong khóa/lớp môn này.");
                await PopulateCoursesAsync(cancellationToken);
                return View(model);
            }

            var team = new Team
            {
                Id = Guid.NewGuid(),
                Name = model.Name.Trim(),
                InviteCode = InviteCodes.New(),
                SemesterId = semester!.Id,
                LeaderId = studentId,
                FormationMode = TeamFormationMode.StudentSelected,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Teams.Add(team);
            db.TeamMembers.Add(new TeamMember
            {
                TeamId = team.Id,
                StudentId = studentId,
                SemesterId = semester.Id,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản đã được thêm vào một nhóm khác. Hãy tải lại trang.");
            await PopulateCoursesAsync(cancellationToken);
            return View(model);
        }
        TempData["Status"] = "Đã tạo nhóm. Hãy gửi mã mời cho bạn cùng nhóm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Join()
    {
        SetPage("Tham gia nhóm");
        return View(new JoinTeamViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Join(JoinTeamViewModel model, CancellationToken cancellationToken)
    {
        SetPage("Tham gia nhóm");
        if (!ModelState.IsValid)
            return View(model);
        var studentId = User.GetUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        Team? team;
        try
        {
            team = await db.Teams.Include(item => item.Members).Include(item => item.Topic).Include(item => item.Semester)
                .FirstOrDefaultAsync(item => item.InviteCode == model.InviteCode.Trim().ToUpperInvariant()
                    && item.Semester.IsActive && !item.Semester.IsArchived && item.Semester.Kind == SemesterKind.Capstone
                    && item.Semester.RegistrationOpensAt <= DateTimeOffset.UtcNow && item.Semester.RegistrationClosesAt >= DateTimeOffset.UtcNow, cancellationToken);
            if (team is null)
            {
                ModelState.AddModelError(nameof(model.InviteCode), "Không tìm thấy nhóm trong đợt đăng ký đồ án đang mở.");
                return View(model);
            }
            if (team.FormationMode == TeamFormationMode.LecturerRandom)
            {
                ModelState.AddModelError(nameof(model.InviteCode), "Nhóm này do giảng viên phân công; không thể tham gia bằng mã mời.");
                return View(model);
            }
            if (!await eligibility.IsEligibleAsync(studentId, team.Semester, cancellationToken))
            {
                ModelState.AddModelError(string.Empty, "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách sinh viên của đợt này.");
                return View(model);
            }
            if (await db.TeamMembers.AnyAsync(item => item.StudentId == studentId && item.SemesterId == team.SemesterId, cancellationToken))
            {
                ModelState.AddModelError(string.Empty, "Bạn đã thuộc một nhóm trong khóa/lớp môn này.");
                return View(model);
            }
            if (team.TopicId is not null)
            {
                ModelState.AddModelError(string.Empty, "Nhóm đã chốt đề tài nên không thể thay đổi thành viên.");
                return View(model);
            }
            if (team.Members.Count >= (team.Topic?.MaxMembersPerTeam ?? 3))
            {
                ModelState.AddModelError(string.Empty, "Nhóm đã đạt sĩ số tối đa của môn này.");
                return View(model);
            }

            db.TeamMembers.Add(new TeamMember
            {
                TeamId = team.Id,
                StudentId = studentId,
                SemesterId = team.SemesterId,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "Bạn vừa được thêm vào nhóm khác hoặc nhóm đã đủ người. Hãy tải lại trang.");
            return View(model);
        }
        TempData["Status"] = $"Bạn đã tham gia nhóm {team.Name}.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCoursesAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = await db.Semesters.AsNoTracking().Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone
                && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now)
            .OrderBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .ToListAsync(cancellationToken);
        var studentId = User.GetUserId();
        var courses = new List<(Guid Id, string Label)>();
        foreach (var semester in candidates)
            if (await eligibility.IsEligibleAsync(studentId, semester, cancellationToken))
                courses.Add((semester.Id, $"{semester.CohortName} · {semester.CourseName} · {semester.Name}"));
        ViewBag.Courses = new SelectList(courses, "Id", "Label");
        ViewBag.HasEligibleCourses = courses.Count > 0;
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "teams";
        ViewData["Title"] = title;
        ViewData["Section"] = "Nhóm của tôi";
    }
}
