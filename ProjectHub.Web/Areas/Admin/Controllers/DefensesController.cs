using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class DefensesController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly UserManager<AppUser> users;

    public DefensesController(AppDbContext db, UserManager<AppUser> users) : base(users)
    {
        this.db = db;
        this.users = users;
    }

    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken ct)
    {
        ViewData["Title"] = "Lịch bảo vệ"; ViewData["Section"] = "Lịch bảo vệ";
        var department = await DepartmentScopeAsync();
        var semesters = await ApplyDepartmentScope(db.Semesters.Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone), department)
            .OrderByDescending(item => item.RegistrationClosesAt)
            .Select(item => new { item.Id, Label = item.CohortName + " · " + item.CourseName + " · " + item.Name + " · " + item.AcademicYear })
            .ToListAsync(ct);
        var selectedSemesterId = semesterId.HasValue && semesters.Any(item => item.Id == semesterId)
            ? semesterId
            : semesters.Select(item => (Guid?)item.Id).FirstOrDefault();
        ViewBag.Semesters = new SelectList(semesters, "Id", "Label", selectedSemesterId);
        ViewBag.SelectedSemesterId = selectedSemesterId;
        ViewBag.HasActiveSemesters = semesters.Count > 0;
        var lecturers = (await users.GetUsersInRoleAsync("Lecturer"))
            .Where(user => user.IsActive && (department is null || user.Department == department))
            .OrderBy(user => user.FullName).Select(user => new { user.Id, user.FullName });
        ViewBag.Lecturers = new SelectList(lecturers, "Id", "FullName");
        return View(selectedSemesterId is null ? [] : await db.Teams.Include(x => x.Topic).Include(x => x.Leader).Include(x => x.DefenseSession).ThenInclude(x => x!.Committee).ThenInclude(x => x.Lecturer).Where(x => x.SemesterId == selectedSemesterId && x.TopicId != null && (department == null || x.Semester.Department == department)).OrderBy(x => x.Topic!.Title).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> PrintMinutes(Guid teamId, CancellationToken ct)
    {
        var team = await db.Teams.AsNoTracking()
            .Include(item => item.Semester)
            .Include(item => item.Topic).ThenInclude(item => item!.Lecturer)
            .Include(item => item.Members).ThenInclude(item => item.Student)
            .Include(item => item.DefenseSession).ThenInclude(item => item!.Committee).ThenInclude(item => item.Lecturer)
            .FirstOrDefaultAsync(item => item.Id == teamId && item.TopicId != null, ct);
        if (team is null || !await CanAccessSemesterAsync(db, team.SemesterId, ct)) return NotFound();

        var session = team.DefenseSession;
        var page = new DefenseMinutesPage(
            team.Id, team.Semester.Name, team.Semester.AcademicYear, team.Name,
            team.Topic?.Title ?? "", team.Topic?.Lecturer.FullName ?? "",
            session?.StartsAt, session?.EndsAt, session?.Room ?? "",
            team.Members.OrderBy(member => member.Student.FullName, StringComparer.Ordinal)
                .Select((member, index) => new DefenseStudentRow(index + 1, member.Student.StudentCode ?? "", member.Student.FullName)).ToList(),
            session?.Committee.OrderBy(member => member.Role).ThenBy(member => member.Lecturer.FullName, StringComparer.Ordinal)
                .Select(member => new DefenseCommitteePerson(member.Lecturer.FullName, member.Role switch
                {
                    CommitteeRole.Chair => "Chủ tọa",
                    CommitteeRole.Secretary => "Thư ký",
                    _ => "Ủy viên"
                })).ToList() ?? [],
            session?.Minutes ?? "");

        ViewData["Title"] = "Biên bản bảo vệ";
        return View("Minutes", page);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCommittee(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == semesterId && item.Kind == SemesterKind.Capstone, ct);
        if (semester is null || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();

        var sessions = await db.DefenseSessions.AsNoTracking()
            .Where(item => item.SemesterId == semesterId)
            .Include(item => item.Committee).ThenInclude(member => member.Lecturer)
            .OrderBy(item => item.StartsAt).ToListAsync(ct);
        var teamIds = sessions.Select(item => item.TeamId).ToHashSet();
        var teams = await db.Teams.AsNoTracking().Where(item => teamIds.Contains(item.Id))
            .Include(item => item.Topic).ThenInclude(topic => topic!.Lecturer)
            .Include(item => item.Members).ThenInclude(member => member.Student)
            .ToDictionaryAsync(item => item.Id, ct);
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Đợt", "Nhóm", "Mã sinh viên", "Sinh viên", "Đề tài", "Giảng viên hướng dẫn", "Thời gian", "Phòng", "Vai trò hội đồng", "Giảng viên hội đồng" }
        };
        foreach (var session in sessions)
        {
            if (!teams.TryGetValue(session.TeamId, out var team)) continue;
            var students = team.Members.OrderBy(member => member.Student.FullName, StringComparer.Ordinal).ToList();
            var committee = session.Committee.OrderBy(member => member.Role).ThenBy(member => member.Lecturer.FullName, StringComparer.Ordinal).ToList();
            var assignments = committee.Select(member => ((string Role, string LecturerName)?)(
                (member.Role switch { CommitteeRole.Chair => "Chủ tọa", CommitteeRole.Secretary => "Thư ký", _ => "Ủy viên" }, member.Lecturer.FullName))).ToList();
            if (assignments.Count == 0) assignments.Add(null);
            foreach (var student in students)
            foreach (var assignment in assignments)
                rows.Add(new[]
                {
                    semester.Name, team.Name, student.Student.StudentCode ?? "", student.Student.FullName,
                    team.Topic?.Title ?? "", team.Topic?.Lecturer.FullName ?? "",
                    $"{session.StartsAt.ToLocalTime():dd/MM/yyyy HH:mm}–{session.EndsAt.ToLocalTime():dd/MM/yyyy HH:mm}", session.Room,
                    assignment?.Role ?? "Chưa phân công", assignment?.LecturerName ?? ""
                });
        }

        var bytes = SimpleXlsxExporter.Create(("Danh sách hội đồng", (IReadOnlyList<IReadOnlyList<string>>)rows));
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Xuất danh sách hội đồng",
            EntityType = "Đợt đồ án", EntityId = semesterId.ToString(),
            Details = $"Đợt={semester.Name}; số phiên bảo vệ={sessions.Count}; định dạng=Excel",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"danh-sach-hoi-dong-{semester.AcademicYear}.xlsx");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Schedule(Guid teamId, DateTimeOffset startsAt, DateTimeOffset endsAt, string room, Guid chairId, Guid secretaryId, List<Guid> memberIds, CancellationToken ct)
    {
        room = room?.Trim() ?? string.Empty;
        memberIds ??= [];
        if (endsAt <= startsAt || room.Length is 0 or > 100 || chairId == secretaryId) { TempData["Error"] = "Kiểm tra thời gian, phòng, chủ tọa và thư ký."; return RedirectToAction(nameof(Index)); }
        var team = await db.Teams.Include(x => x.Topic).Include(x => x.Semester).FirstOrDefaultAsync(x => x.Id == teamId && x.TopicId != null, ct);
        if (team?.Topic is null || team.Semester.IsArchived || !team.Semester.IsActive || !await CanAccessSemesterAsync(db, team.SemesterId, ct)) return NotFound();
        if (await db.Evaluations.AnyAsync(x => x.TeamId == teamId && x.Kind == EvaluationKind.DefenseCommittee, ct))
        {
            TempData["Error"] = "Đã có phiếu chấm bảo vệ; không thể thay đổi hội đồng.";
            return RedirectToAction(nameof(Index));
        }
        var committeeIds = memberIds.Append(chairId).Append(secretaryId).Distinct().ToList();
        if (committeeIds.Count < 3 || committeeIds.Contains(team.Topic.LecturerId)) { TempData["Error"] = "Hội đồng cần ít nhất 3 người và không thể có giảng viên hướng dẫn."; return RedirectToAction(nameof(Index)); }
        var department = await DepartmentScopeAsync();
        foreach (var id in committeeIds)
        {
            var person = await users.FindByIdAsync(id.ToString());
            if (person is null || !person.IsActive || (department is not null && !string.Equals(person.Department?.Trim(), department, StringComparison.OrdinalIgnoreCase))
                || !await users.IsInRoleAsync(person, "Lecturer"))
            {
                TempData["Error"] = "Thành viên hội đồng phải là giảng viên đang hoạt động trong phạm vi được quản lý.";
                return RedirectToAction(nameof(Index));
            }
        }
        var overlap = await db.DefenseCommitteeMembers.Include(x => x.DefenseSession).AnyAsync(x => committeeIds.Contains(x.LecturerId) && x.DefenseSession.TeamId != teamId && x.DefenseSession.StartsAt < endsAt && x.DefenseSession.EndsAt > startsAt, ct);
        var roomConflict = await db.DefenseSessions.AnyAsync(x => x.TeamId != teamId && x.Room == room.Trim() && x.StartsAt < endsAt && x.EndsAt > startsAt, ct);
        if (overlap || roomConflict) { TempData["Error"] = overlap ? "Có thành viên hội đồng bị trùng lịch." : "Phòng đã có lịch bảo vệ trong khung giờ này."; return RedirectToAction(nameof(Index)); }
        var session = await db.DefenseSessions.Include(x => x.Committee).FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
        if (session is null) { session = new DefenseSession { Id = Guid.NewGuid(), TeamId = teamId, SemesterId = team.SemesterId }; db.DefenseSessions.Add(session); }
        session.StartsAt = startsAt; session.EndsAt = endsAt; session.Room = room.Trim(); session.ChairId = chairId; session.SecretaryId = secretaryId; session.Committee.Clear();
        foreach (var id in committeeIds) session.Committee.Add(new DefenseCommitteeMember { Id = Guid.NewGuid(), DefenseSessionId = session.Id, LecturerId = id, Role = id == chairId ? CommitteeRole.Chair : id == secretaryId ? CommitteeRole.Secretary : CommitteeRole.Member });
        db.AddAuditLog(this, "Cập nhật lịch và hội đồng bảo vệ", "DefenseSession", session.Id.ToString(),
            $"Nhóm={team.Name}; thời gian={startsAt:O}–{endsAt:O}; phòng={room}; thành viên={string.Join(",", committeeIds)}");
        await db.SaveChangesAsync(ct); TempData["Status"] = "Đã lưu lịch và hội đồng bảo vệ."; return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoAssignCommittee(Guid teamId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var team = await db.Teams.Include(item => item.Topic).Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == teamId && item.TopicId != null, ct);
        if (team?.Topic is null || team.Semester.IsArchived || !team.Semester.IsActive
            || !await CanAccessSemesterAsync(db, team.SemesterId, ct)) return NotFound();

        var session = await db.DefenseSessions.Include(item => item.Committee)
            .FirstOrDefaultAsync(item => item.TeamId == teamId, ct);
        if (session is null || session.EndsAt <= session.StartsAt)
        {
            TempData["Error"] = "Lưu thời gian bảo vệ trước khi tự phân công hội đồng.";
            return RedirectToAction(nameof(Index));
        }
        if (await db.Evaluations.AnyAsync(item => item.TeamId == teamId && item.Kind == EvaluationKind.DefenseCommittee, ct))
        {
            TempData["Error"] = "Đã có phiếu chấm bảo vệ; không thể thay đổi hội đồng.";
            return RedirectToAction(nameof(Index));
        }

        var department = await DepartmentScopeAsync();
        var lecturers = (await users.GetUsersInRoleAsync("Lecturer"))
            .Where(person => person.IsActive && (department is null || person.Department == department)
                && person.Id != team.Topic.LecturerId)
            .ToList();
        var overlappingLecturers = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(member => member.DefenseSessionId != session.Id
                && member.DefenseSession.StartsAt < session.EndsAt
                && member.DefenseSession.EndsAt > session.StartsAt)
            .Select(member => member.LecturerId).Distinct().ToListAsync(ct);
        var unavailable = overlappingLecturers.ToHashSet();
        var workloads = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(member => member.DefenseSession.SemesterId == session.SemesterId
                && member.DefenseSessionId != session.Id)
            .GroupBy(member => member.LecturerId)
            .Select(group => new { LecturerId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.LecturerId, item => item.Count, ct);
        var selected = new List<AppUser>(3);
        foreach (var _ in Enumerable.Range(0, 3))
        {
            var lecturer = lecturers.Where(person => !unavailable.Contains(person.Id)
                    && selected.All(existing => existing.Id != person.Id))
                .OrderBy(person => ResearchFit(person.ResearchAreas, team.Topic.Field, team.Topic.Title))
                .ThenBy(person => workloads.GetValueOrDefault(person.Id))
                .ThenBy(person => person.FullName, StringComparer.Ordinal)
                .FirstOrDefault();
            if (lecturer is null)
            {
                TempData["Error"] = "Không đủ ba giảng viên phù hợp và không trùng lịch để lập hội đồng.";
                return RedirectToAction(nameof(Index));
            }
            selected.Add(lecturer);
            workloads[lecturer.Id] = workloads.GetValueOrDefault(lecturer.Id) + 1;
        }

        session.ChairId = selected[0].Id;
        session.SecretaryId = selected[1].Id;
        session.Committee.Clear();
        for (var index = 0; index < selected.Count; index++)
        {
            session.Committee.Add(new DefenseCommitteeMember
            {
                Id = Guid.NewGuid(),
                DefenseSessionId = session.Id,
                LecturerId = selected[index].Id,
                Role = index switch
                {
                    0 => CommitteeRole.Chair,
                    1 => CommitteeRole.Secretary,
                    _ => CommitteeRole.Member
                }
            });
        }

        db.AddAuditLog(this, "Tự phân công hội đồng bảo vệ", "DefenseSession", session.Id.ToString(),
            $"Nhóm={team.Name}; thành viên={string.Join(",", selected.Select(item => item.Id))}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Đã tự phân công hội đồng cho {team.Name}, ưu tiên chuyên môn và tải phân công.";
        return RedirectToAction(nameof(Index));
    }

    private static int ResearchFit(string researchAreas, string field, string title)
    {
        var terms = (field + " " + title).Split([' ', ',', ';', '/', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return researchAreas.Split([' ', ',', ';', '/', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Count(terms.Contains) == 0 ? 1 : 0;
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMinutes(Guid teamId, string minutes, CancellationToken ct)
    {
        var session = await db.DefenseSessions.FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
        if (session is null || await db.Semesters.AnyAsync(x => x.Id == session.SemesterId && (!x.IsActive || x.IsArchived), ct)
            || !await CanAccessSemesterAsync(db, session.SemesterId, ct)) return NotFound();
        session.Minutes = minutes.Trim();
        db.AddAuditLog(this, "Cập nhật biên bản bảo vệ", "DefenseSession", session.Id.ToString(), $"Độ dài nội dung={session.Minutes.Length} ký tự");
        await db.SaveChangesAsync(ct); return RedirectToAction(nameof(Index));
    }
}
