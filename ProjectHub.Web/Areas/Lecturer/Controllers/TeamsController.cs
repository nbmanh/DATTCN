using System.Data;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class TeamsController(AppDbContext db, UserManager<AppUser> userManager) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage("Nhóm hướng dẫn");
        var lecturerId = User.GetUserId();
        var teams = await db.Teams.AsNoTracking()
            .Include(item => item.Topic).ThenInclude(item => item!.Semester)
            .Include(item => item.Semester)
            .Include(item => item.Leader)
            .Include(item => item.Members).ThenInclude(item => item.Student)
            .Where(item => (item.Semester.LecturerId == lecturerId || (item.Topic != null && item.Topic.LecturerId == lecturerId))
                && (!semesterId.HasValue || item.SemesterId == semesterId.Value))
            .OrderBy(item => item.Topic!.Semester.Name)
            .ThenBy(item => item.Topic!.Title)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);
        ViewBag.Students = (await userManager.GetUsersInRoleAsync("Student"))
            .Where(student => student.IsActive)
            .OrderBy(student => student.FullName)
            .ToList();
        ViewBag.Semesters = await db.Semesters.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId))
            .OrderBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .ToListAsync(cancellationToken);
        ViewBag.SelectedSemesterId = semesterId;
        var selectedSemester = semesterId.HasValue
            ? await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == semesterId.Value
                && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), cancellationToken)
            : null;
        ViewBag.CanRandomize = selectedSemester is { IsActive: true, IsArchived: false }
            && !await db.MatchingRuns.AnyAsync(item => item.SemesterId == selectedSemester.Id, cancellationToken);
        ViewBag.RosterCount = selectedSemester is null ? 0 : await db.SemesterStudentRecords.CountAsync(item => item.SemesterId == selectedSemester.Id, cancellationToken);
        ViewBag.GroupedCount = selectedSemester is null ? 0 : await db.TeamMembers.Where(item => item.SemesterId == selectedSemester.Id)
            .Select(item => item.StudentId).Distinct().CountAsync(cancellationToken);
        return View(teams);
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage("Tạo nhóm");
        var model = new LecturerTeamFormViewModel { SemesterId = semesterId ?? Guid.Empty };
        await PopulateOptionsAsync(cancellationToken);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LecturerTeamFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage("Tạo nhóm");
        var lecturerId = User.GetUserId();
        var semester = await db.Semesters.FirstOrDefaultAsync(
            item => item.Id == model.SemesterId && item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
                && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), cancellationToken);
        if (semester is null || !semester.IsActive)
            ModelState.AddModelError(nameof(model.SemesterId), "Hãy chọn một đợt đồ án đang được phân công và mở.");
        var topic = model.TopicId.HasValue
            ? await db.Topics.FirstOrDefaultAsync(item => item.Id == model.TopicId.Value && item.LecturerId == lecturerId && item.Status == TopicStatus.Open, cancellationToken)
            : null;
        if (model.TopicId.HasValue && (topic is null || semester is null || topic.SemesterId != semester.Id))
            ModelState.AddModelError(nameof(model.TopicId), "Chỉ chọn đề tài đã được duyệt, đang mở trong đúng đợt.");
        if (model.StudentId == Guid.Empty)
            ModelState.AddModelError(nameof(model.StudentId), "Vui lòng chọn sinh viên làm nhóm trưởng.");

        var leader = model.StudentId == Guid.Empty ? null : await userManager.FindByIdAsync(model.StudentId.ToString());
        if (leader is null || !leader.IsActive || !await userManager.IsInRoleAsync(leader, "Student"))
            ModelState.AddModelError(nameof(model.StudentId), "Sinh viên không hợp lệ hoặc đã bị khóa.");
        else if (semester is not null && !await IsEligibleForSemesterAsync(leader, semester, cancellationToken))
            ModelState.AddModelError(nameof(model.StudentId), "Sinh viên chưa đủ điều kiện hoặc chưa có trong danh sách của đợt này.");
        else if (semester is not null && await db.TeamMembers.AnyAsync(
                     item => item.StudentId == leader.Id && item.SemesterId == semester.Id, cancellationToken))
            ModelState.AddModelError(nameof(model.StudentId), "Sinh viên đã thuộc một nhóm trong đợt này.");

        if (topic is not null && await db.Teams.CountAsync(item => item.TopicId == topic.Id, cancellationToken) >= topic.MaxTeams)
            ModelState.AddModelError(nameof(model.TopicId), "Đề tài đã đạt số nhóm tối đa.");

        if (!ModelState.IsValid || semester is null || leader is null)
        {
            await PopulateOptionsAsync(cancellationToken);
            return View(model);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await db.TeamMembers.AnyAsync(item => item.StudentId == leader.Id && item.SemesterId == semester.Id, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.StudentId), "Sinh viên vừa được thêm vào một nhóm khác.");
            await PopulateOptionsAsync(cancellationToken);
            return View(model);
        }
        if (topic is not null && await db.Teams.CountAsync(item => item.TopicId == topic.Id, cancellationToken) >= topic.MaxTeams)
        {
            ModelState.AddModelError(nameof(model.TopicId), "Đề tài vừa đạt số nhóm tối đa.");
            await PopulateOptionsAsync(cancellationToken);
            return View(model);
        }
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = model.Name.Trim(),
            InviteCode = InviteCodes.New(),
            TopicId = topic?.Id,
            SemesterId = semester.Id,
            LeaderId = leader.Id,
            FormationMode = TeamFormationMode.LecturerManual,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Teams.Add(team);
        db.TeamMembers.Add(new TeamMember
        {
            TeamId = team.Id,
            StudentId = leader.Id,
            SemesterId = semester.Id,
            JoinedAt = DateTimeOffset.UtcNow
        });

        try
        {
            if (topic is not null)
                topic.CurrentTeams = await db.Teams.CountAsync(item => item.TopicId == topic.Id, cancellationToken) + 1;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "Không tạo được nhóm; sinh viên có thể vừa được xếp vào nhóm khác.");
            await PopulateOptionsAsync(cancellationToken);
            return View(model);
        }

        TempData["Status"] = "Đã tạo nhóm và thêm nhóm trưởng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Randomize(Guid semesterId, int maxMembersPerGroup, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId
            && item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), ct);
        if (semester is null) return NotFound();
        if (maxMembersPerGroup is < 2 or > 6)
        {
            TempData["Error"] = "Sĩ số mỗi nhóm phải từ 2 đến 6 sinh viên.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        if (await db.MatchingRuns.AnyAsync(item => item.SemesterId == semesterId, ct))
        {
            TempData["Error"] = "Đợt đã chạy ghép đề tài; không thể chia lại nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var rosterIds = await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Select(item => item.StudentId).Distinct().ToListAsync(ct);
        var groupedIds = await db.TeamMembers.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Select(item => item.StudentId).Distinct().ToListAsync(ct);
        var studentsInRole = await userManager.GetUsersInRoleAsync("Student");
        var studentLookup = studentsInRole.Where(item => rosterIds.Contains(item.Id) && !groupedIds.Contains(item.Id) && item.IsActive)
            .ToDictionary(item => item.Id);
        var students = studentLookup.Values
            .Where(student => (!semester.MinimumGpa.HasValue || student.GPA.HasValue && student.GPA.Value >= semester.MinimumGpa.Value)
                && (!semester.MinimumCredits.HasValue || student.CompletedCredits.HasValue && student.CompletedCredits.Value >= semester.MinimumCredits.Value)
                && (string.IsNullOrWhiteSpace(semester.Department) || string.Equals(student.Department, semester.Department, StringComparison.OrdinalIgnoreCase))
                && (string.IsNullOrWhiteSpace(semester.Major) || string.Equals(student.Major, semester.Major, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(student => student.Id).ToList();

        if (students.Count == 0)
        {
            TempData["Error"] = groupedIds.Count > 0
                ? "Không còn sinh viên đủ điều kiện chưa có nhóm để chia."
                : "Chưa có sinh viên đủ điều kiện trong danh sách môn này.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        for (var index = students.Count - 1; index > 0; index--)
        {
            var swapIndex = RandomNumberGenerator.GetInt32(index + 1);
            (students[index], students[swapIndex]) = (students[swapIndex], students[index]);
        }

        var currentTeamCount = await db.Teams.CountAsync(item => item.SemesterId == semesterId, ct);
        var createdTeams = 0;
        for (var start = 0; start < students.Count; start += maxMembersPerGroup)
        {
            var members = students.Skip(start).Take(maxMembersPerGroup).ToList();
            var team = new Team
            {
                Id = Guid.NewGuid(), Name = $"Nhóm chia ngẫu nhiên {currentTeamCount + createdTeams + 1:00}",
                InviteCode = InviteCodes.New(), SemesterId = semesterId, LeaderId = members[0].Id,
                FormationMode = TeamFormationMode.LecturerRandom, CreatedAt = DateTimeOffset.UtcNow
            };
            db.Teams.Add(team);
            foreach (var student in members)
                db.TeamMembers.Add(new TeamMember
                {
                    TeamId = team.Id, StudentId = student.Id, SemesterId = semesterId, JoinedAt = DateTimeOffset.UtcNow
                });
            createdTeams++;
        }

        db.AddAuditLog(this, "Chia nhóm ngẫu nhiên", "Semester", semesterId.ToString(),
            $"Số sinh viên={students.Count}; số nhóm={createdTeams}; sĩ số tối đa={maxMembersPerGroup}");
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Danh sách nhóm vừa thay đổi. Tải lại trang rồi thử lại.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        TempData["Status"] = $"Đã chia ngẫu nhiên {students.Count} sinh viên thành {createdTeams} nhóm. Nhóm tự chọn hiện có được giữ nguyên.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        SetPage("Sửa nhóm");
        var team = await GetManagedTeamAsync(id, cancellationToken);
        if (team is null || !team.Semester.IsActive || team.Semester.IsArchived)
            return NotFound();
        return View(new LecturerTeamFormViewModel { Id = team.Id, SemesterId = team.SemesterId, TopicId = team.TopicId, Name = team.Name });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, LecturerTeamFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage("Sửa nhóm");
        var team = await GetManagedTeamAsync(id, cancellationToken);
        if (team is null)
            return NotFound();
        if (!team.Semester.IsActive || team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; nhóm chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (!ModelState.IsValid)
            return View(model);
        team.Name = model.Name.Trim();
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = "Đã cập nhật tên nhóm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var team = await GetManagedTeamAsync(id, cancellationToken);
        if (team is null)
            return NotFound();
        if (await db.Submissions.AnyAsync(item => item.TeamId == id, cancellationToken)
            || await db.Evaluations.AnyAsync(item => item.TeamId == id, cancellationToken))
        {
            TempData["Error"] = "Không thể xóa nhóm đã có bài nộp hoặc điểm để tránh mất hồ sơ học tập.";
            return RedirectToAction(nameof(Index));
        }
        if (!team.Semester.IsActive || team.Semester.IsArchived || team.TopicId is not null)
        {
            TempData["Error"] = "Không thể xóa nhóm đã chốt đề tài hoặc thuộc đợt đã đóng.";
            return RedirectToAction(nameof(Index));
        }

        var topic = team.Topic;
        db.Teams.Remove(team);
        if (topic is not null)
            topic.CurrentTeams = Math.Max(0, topic.CurrentTeams - 1);
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = "Đã xóa nhóm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(Guid id, Guid studentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var team = await GetManagedTeamAsync(id, cancellationToken);
        if (team is null)
            return NotFound();
        if (!team.Semester.IsActive || team.Semester.IsArchived || team.TopicId is not null)
        {
            TempData["Error"] = "Không thể đổi thành viên sau khi đợt đã đóng hoặc nhóm đã chốt đề tài.";
            return RedirectToAction(nameof(Index));
        }
        var student = await userManager.FindByIdAsync(studentId.ToString());
        if (student is null || !student.IsActive || !await userManager.IsInRoleAsync(student, "Student"))
        {
            TempData["Error"] = "Không tìm thấy sinh viên đang hoạt động.";
            return RedirectToAction(nameof(Index));
        }
        if (!await IsEligibleForSemesterAsync(student, team.Semester, cancellationToken))
        {
            TempData["Error"] = "Sinh viên chưa đủ điều kiện hoặc chưa có trong danh sách của đợt này.";
            return RedirectToAction(nameof(Index));
        }
        var members = await db.TeamMembers.Where(item => item.TeamId == id).ToListAsync(cancellationToken);
        var maxMembers = team.Topic?.MaxMembersPerTeam ?? 3;
        if (members.Count >= maxMembers)
        {
            TempData["Error"] = $"Nhóm đã đủ {maxMembers} thành viên.";
            return RedirectToAction(nameof(Index));
        }
        if (await db.TeamMembers.AnyAsync(item => item.StudentId == studentId && item.SemesterId == team.SemesterId, cancellationToken))
        {
            TempData["Error"] = "Sinh viên đã thuộc một nhóm khác trong đợt này.";
            return RedirectToAction(nameof(Index));
        }

        db.TeamMembers.Add(new TeamMember
        {
            TeamId = id,
            StudentId = studentId,
            SemesterId = team.SemesterId,
            JoinedAt = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Status"] = $"Đã thêm {student.FullName} vào nhóm.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Không thể thêm sinh viên. Hãy tải lại danh sách nhóm.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(Guid id, Guid studentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var team = await GetManagedTeamAsync(id, cancellationToken);
        if (team is null)
            return NotFound();
        if (!team.Semester.IsActive || team.Semester.IsArchived || team.TopicId is not null)
        {
            TempData["Error"] = "Không thể đổi thành viên sau khi đợt đã đóng hoặc nhóm đã chốt đề tài.";
            return RedirectToAction(nameof(Index));
        }
        var member = await db.TeamMembers.FirstOrDefaultAsync(
            item => item.TeamId == id && item.StudentId == studentId, cancellationToken);
        if (member is null)
            return NotFound();
        var members = await db.TeamMembers.Where(item => item.TeamId == id).ToListAsync(cancellationToken);
        if (members.Count <= 1)
        {
            TempData["Error"] = "Không thể xóa thành viên cuối cùng. Hãy xóa nhóm nếu nhóm chưa có bài nộp.";
            return RedirectToAction(nameof(Index));
        }

        db.TeamMembers.Remove(member);
        if (team.LeaderId == studentId)
            team.LeaderId = members.Where(item => item.StudentId != studentId).OrderBy(item => item.JoinedAt).First().StudentId;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = "Đã xóa sinh viên khỏi nhóm.";
        return RedirectToAction(nameof(Index));
    }

    private Task<Team?> GetManagedTeamAsync(Guid id, CancellationToken cancellationToken) => db.Teams
        .Include(item => item.Topic)
        .Include(item => item.Semester)
        .Include(item => item.Members)
        .FirstOrDefaultAsync(item => item.Id == id && (item.Semester.LecturerId == User.GetUserId()
            || (item.Topic != null && item.Topic.LecturerId == User.GetUserId())), cancellationToken);

    private async Task PopulateOptionsAsync(CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var semesters = await db.Semesters.AsNoTracking()
            .Where(item => (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)) && item.IsActive)
            .OrderBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .Select(item => new { item.Id, Label = item.CohortName + " · " + item.CourseName + " · " + item.Name })
            .ToListAsync(cancellationToken);
        var topics = await db.Topics.AsNoTracking().Include(item => item.Semester)
            .Where(item => item.LecturerId == lecturerId && item.Status == TopicStatus.Open && item.Semester.IsActive && !item.Semester.IsArchived
                && (item.Semester.LecturerId == lecturerId || item.Semester.Topics.Any(topic => topic.LecturerId == lecturerId)))
            .OrderBy(item => item.Semester.CohortName).ThenBy(item => item.Title)
            .Select(item => new { item.Id, Label = item.Semester.CohortName + " · " + item.Semester.CourseName + " · " + item.Title })
            .ToListAsync(cancellationToken);
        var students = (await userManager.GetUsersInRoleAsync("Student"))
            .Where(item => item.IsActive).OrderBy(item => item.FullName).ToList();
        ViewBag.Semesters = new SelectList(semesters, "Id", "Label");
        ViewBag.Topics = new SelectList(topics, "Id", "Label");
        ViewBag.Students = new SelectList(students, "Id", "FullName");
    }

    private async Task<bool> IsEligibleForSemesterAsync(AppUser student, Semester semester, CancellationToken ct)
    {
        if (!student.IsActive
            || (semester.MinimumGpa.HasValue && (!student.GPA.HasValue || student.GPA.Value < semester.MinimumGpa.Value))
            || (semester.MinimumCredits.HasValue && (!student.CompletedCredits.HasValue || student.CompletedCredits.Value < semester.MinimumCredits.Value))
            || (!string.IsNullOrWhiteSpace(semester.Department) && student.Department != semester.Department)
            || (!string.IsNullOrWhiteSpace(semester.Major) && student.Major != semester.Major))
            return false;

        return await db.SemesterStudentRecords.AnyAsync(item => item.SemesterId == semester.Id && item.StudentId == student.Id, ct);
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "teams";
        ViewData["Title"] = title;
        ViewData["Section"] = "Nhóm hướng dẫn";
    }
}
