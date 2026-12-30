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
        ViewData["Title"] = "Hội đồng chấm đồ án";
        ViewData["Section"] = "Lịch bảo vệ";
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

        if (selectedSemesterId is null)
        {
            ViewBag.Councils = new List<DefenseCouncilGroupItem>();
            ViewBag.UnassignedTeams = new List<UnassignedTeamItem>();
            ViewBag.LecturerWorkloads = new List<LecturerWorkloadItem>();
            ViewBag.Lecturers = new List<SelectListItem>();
            return View(new List<Team>());
        }

        var lecturerUsers = (await users.GetUsersInRoleAsync("Lecturer"))
            .Where(user => user.IsActive && (department is null || user.Department == department))
            .OrderBy(user => user.FullName)
            .ToList();

        // Load all Capstone teams in semester
        var allTeams = await db.Teams
            .Include(x => x.Topic).ThenInclude(x => x!.Lecturer)
            .Include(x => x.Leader)
            .Include(x => x.Members).ThenInclude(x => x.Student)
            .Include(x => x.ReviewerAssignment).ThenInclude(x => x!.Reviewer)
            .Include(x => x.DefenseSession).ThenInclude(x => x!.Committee).ThenInclude(x => x.Lecturer)
            .Where(x => x.SemesterId == selectedSemesterId && x.TopicId != null && (department == null || x.Semester.Department == department))
            .OrderBy(x => x.Topic!.Title)
            .ToListAsync(ct);

        // Map CourseClass name for each student in this semester
        var studentIds = allTeams.SelectMany(t => t.Members.Select(m => m.StudentId)).Distinct().ToList();
        var studentClassMap = await db.SemesterStudentRecords
            .Where(r => r.SemesterId == selectedSemesterId && studentIds.Contains(r.StudentId))
            .Include(r => r.CourseClass)
            .ToDictionaryAsync(r => r.StudentId, r => r.CourseClass != null ? r.CourseClass.Name : "Lớp đồ án", ct);

        // Group teams into Councils
        var councilGroups = new List<DefenseCouncilGroupItem>();
        var unassignedTeams = new List<UnassignedTeamItem>();

        var assignedTeams = allTeams.Where(t => t.DefenseSession != null && !string.IsNullOrWhiteSpace(t.DefenseSession.Room)).ToList();
        var rawUnassigned = allTeams.Where(t => t.DefenseSession == null || string.IsNullOrWhiteSpace(t.DefenseSession.Room)).ToList();

        foreach (var t in rawUnassigned)
        {
            var firstStudent = t.Members.FirstOrDefault()?.StudentId;
            var className = firstStudent.HasValue && studentClassMap.TryGetValue(firstStudent.Value, out var cName) ? cName : "Lớp học phần";
            unassignedTeams.Add(new UnassignedTeamItem
            {
                TeamId = t.Id,
                TeamName = t.Name,
                TopicTitle = t.Topic?.Title ?? "Chưa rõ đề tài",
                CourseClassName = className,
                AdvisorId = t.Topic?.LecturerId ?? Guid.Empty,
                AdvisorName = t.Topic?.Lecturer.FullName ?? "Chưa rõ",
                TopicField = t.Topic?.Field ?? "",
                Students = t.Members.Select(m => $"{m.Student.FullName} ({m.Student.StudentCode})").ToList()
            });
        }

        // Group assigned teams by CouncilCode (or fallback to Room + StartsAt)
        var groupedByCouncil = assignedTeams.GroupBy(t => 
            !string.IsNullOrWhiteSpace(t.DefenseSession!.CouncilCode) 
                ? t.DefenseSession.CouncilCode.Trim() 
                : $"HĐ_{t.DefenseSession.Room}_{t.DefenseSession.StartsAt:yyyyMMdd_HHmm}")
            .OrderBy(g => g.Key);

        foreach (var g in groupedByCouncil)
        {
            var firstSession = g.First().DefenseSession!;
            var councilItem = new DefenseCouncilGroupItem
            {
                CouncilCode = !string.IsNullOrWhiteSpace(firstSession.CouncilCode) ? firstSession.CouncilCode : g.Key,
                Room = firstSession.Room,
                StartsAt = firstSession.StartsAt,
                EndsAt = firstSession.EndsAt,
                ChairId = firstSession.ChairId,
                SecretaryId = firstSession.SecretaryId,
                MemberId = firstSession.Committee.FirstOrDefault(c => c.Role == CommitteeRole.Member)?.LecturerId
            };

            councilItem.Committee = firstSession.Committee.OrderBy(c => c.Role).Select(c => new CouncilLecturerItem
            {
                LecturerId = c.LecturerId,
                FullName = c.Lecturer.FullName,
                Role = c.Role,
                CurrentCouncilTeamsCount = g.Count()
            }).ToList();

            var conflictMsgs = new List<string>();

            foreach (var t in g)
            {
                var firstStudent = t.Members.FirstOrDefault()?.StudentId;
                var className = firstStudent.HasValue && studentClassMap.TryGetValue(firstStudent.Value, out var cName) ? cName : "Lớp học phần";
                var isConflict = councilItem.Committee.Any(c => c.LecturerId == t.Topic?.LecturerId);
                var conflictLec = councilItem.Committee.FirstOrDefault(c => c.LecturerId == t.Topic?.LecturerId)?.FullName;

                if (isConflict && conflictLec != null)
                {
                    conflictMsgs.Add($"{conflictLec} là GVHD của {t.Name}");
                }

                councilItem.Teams.Add(new CouncilTeamItem
                {
                    TeamId = t.Id,
                    TeamName = t.Name,
                    TopicTitle = t.Topic?.Title ?? "",
                    CourseClassName = className,
                    AdvisorId = t.Topic?.LecturerId ?? Guid.Empty,
                    AdvisorName = t.Topic?.Lecturer.FullName ?? "",
                    ReviewerName = t.ReviewerAssignment?.Reviewer.FullName ?? "Chưa phân công",
                    Students = t.Members.Select(m => $"{m.Student.FullName} ({m.Student.StudentCode})").ToList(),
                    HasConflictOfInterest = isConflict,
                    ConflictLecturerName = conflictLec,
                    Minutes = t.DefenseSession?.Minutes ?? ""
                });
            }

            councilItem.HasConflict = conflictMsgs.Count > 0;
            councilItem.ConflictSummary = conflictMsgs.Count > 0 ? string.Join("; ", conflictMsgs) : null;
            councilGroups.Add(councilItem);
        }

        // Calculate Lecturer Workloads across this semester
        var councilCountMap = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(m => m.DefenseSession.SemesterId == selectedSemesterId)
            .GroupBy(m => m.LecturerId)
            .Select(g => new { LecturerId = g.Key, Count = g.Select(x => x.DefenseSession.CouncilCode).Distinct().Count(), TotalTeams = g.Count() })
            .ToDictionaryAsync(x => x.LecturerId, ct);

        var reviewerCountMap = await db.ReviewerAssignments.AsNoTracking()
            .Where(r => r.Team.SemesterId == selectedSemesterId)
            .GroupBy(r => r.ReviewerId)
            .Select(g => new { LecturerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.LecturerId, x => x.Count, ct);

        var advisorCountMap = allTeams.GroupBy(t => t.Topic!.LecturerId)
            .ToDictionary(g => g.Key, g => g.Count());

        var workloadList = lecturerUsers.Select(u =>
        {
            councilCountMap.TryGetValue(u.Id, out var cInfo);
            return new LecturerWorkloadItem(
                u.Id,
                u.FullName,
                u.ResearchAreas,
                cInfo?.Count ?? 0,
                reviewerCountMap.GetValueOrDefault(u.Id, 0),
                advisorCountMap.GetValueOrDefault(u.Id, 0),
                cInfo?.TotalTeams ?? 0
            );
        }).OrderByDescending(w => w.TotalTeamsToGrade).ThenBy(w => w.FullName).ToList();

        ViewBag.Councils = councilGroups;
        ViewBag.UnassignedTeams = unassignedTeams;
        ViewBag.LecturerWorkloads = workloadList;
        ViewBag.Lecturers = lecturerUsers.Select(u => new SelectListItem
        {
            Value = u.Id.ToString(),
            Text = $"{u.FullName} ({councilCountMap.GetValueOrDefault(u.Id)?.TotalTeams ?? 0} nhóm chấm)"
        }).ToList();

        return View(allTeams);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCouncil(
        Guid semesterId,
        string councilCode,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string room,
        Guid chairId,
        Guid secretaryId,
        Guid? memberId,
        List<Guid> teamIds,
        CancellationToken ct)
    {
        councilCode = (councilCode ?? "").Trim();
        room = (room ?? "").Trim();
        teamIds ??= new List<Guid>();

        if (string.IsNullOrWhiteSpace(councilCode) || string.IsNullOrWhiteSpace(room))
        {
            TempData["Error"] = "Vui lòng nhập Tên hội đồng và Phòng báo cáo.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (endsAt <= startsAt)
        {
            TempData["Error"] = "Thời gian kết thúc phải sau thời gian bắt đầu ca báo cáo.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (chairId == secretaryId || (memberId.HasValue && (memberId.Value == chairId || memberId.Value == secretaryId)))
        {
            TempData["Error"] = "Các giảng viên trong cùng một hội đồng chấm không được trùng nhau.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (teamIds.Count == 0)
        {
            TempData["Error"] = "Vui lòng chọn ít nhất một nhóm đồ án báo cáo tại Hội đồng này.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var committeeIds = new List<Guid> { chairId, secretaryId };
        if (memberId.HasValue && memberId.Value != Guid.Empty)
        {
            committeeIds.Add(memberId.Value);
        }

        // Validate lecturer roles & active status
        var department = await DepartmentScopeAsync();
        foreach (var id in committeeIds)
        {
            var person = await users.FindByIdAsync(id.ToString());
            if (person is null || !person.IsActive || (department is not null && !string.Equals(person.Department?.Trim(), department, StringComparison.OrdinalIgnoreCase))
                || !await users.IsInRoleAsync(person, "Lecturer"))
            {
                TempData["Error"] = "Thành viên hội đồng phải là giảng viên đang hoạt động trong khoa.";
                return RedirectToAction(nameof(Index), new { semesterId });
            }
        }

        // Check overlap with OTHER councils:
        // 1. Room conflict with OTHER councils at overlapping time:
        var otherRoomSessions = await db.DefenseSessions.AsNoTracking()
            .Where(s => s.SemesterId == semesterId && s.CouncilCode != councilCode && s.Room == room && s.StartsAt < endsAt && s.EndsAt > startsAt)
            .AnyAsync(ct);
        if (otherRoomSessions)
        {
            TempData["Error"] = $"Phòng {room} đã có Hội đồng khác sử dụng trong khung giờ này. Vui lòng chọn phòng hoặc giờ khác.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        // 2. Lecturer overlap with OTHER councils at overlapping time:
        var overlappingLecturers = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(m => committeeIds.Contains(m.LecturerId) 
                     && m.DefenseSession.SemesterId == semesterId 
                     && m.DefenseSession.CouncilCode != councilCode 
                     && m.DefenseSession.StartsAt < endsAt 
                     && m.DefenseSession.EndsAt > startsAt)
            .Select(m => m.Lecturer.FullName)
            .Distinct()
            .ToListAsync(ct);

        if (overlappingLecturers.Count > 0)
        {
            TempData["Error"] = $"Giảng viên {string.Join(", ", overlappingLecturers)} đã có lịch chấm tại Hội đồng khác trong khung giờ này. Vui lòng kiểm tra lại.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        // Check for evaluations lock
        var teamsWithEvaluations = await db.Evaluations.AsNoTracking()
            .Where(e => teamIds.Contains(e.TeamId) && e.Kind == EvaluationKind.DefenseCommittee)
            .Select(e => e.Team.Name)
            .Distinct()
            .ToListAsync(ct);

        if (teamsWithEvaluations.Count > 0)
        {
            TempData["Error"] = $"Nhóm {string.Join(", ", teamsWithEvaluations)} đã có phiếu chấm điểm bảo vệ; không thể sửa hội đồng.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        // Find existing teams previously in this council that are now removed:
        var previouslyInCouncil = await db.DefenseSessions
            .Where(s => s.SemesterId == semesterId && s.CouncilCode == councilCode && !teamIds.Contains(s.TeamId))
            .ToListAsync(ct);
        foreach (var oldSession in previouslyInCouncil)
        {
            db.DefenseSessions.Remove(oldSession);
        }

        // Update or create DefenseSession for each team in teamIds
        var teamsToAssign = await db.Teams
            .Include(t => t.Topic).ThenInclude(t => t!.Lecturer)
            .Include(t => t.DefenseSession).ThenInclude(s => s!.Committee)
            .Where(t => teamIds.Contains(t.Id))
            .ToListAsync(ct);

        var conflictWarnings = new List<string>();

        foreach (var team in teamsToAssign)
        {
            // Check conflict of interest
            if (team.Topic != null && committeeIds.Contains(team.Topic.LecturerId))
            {
                conflictWarnings.Add($"ThS. {team.Topic.Lecturer.FullName} là GVHD của {team.Name}");
            }

            var session = team.DefenseSession;
            if (session == null)
            {
                session = new DefenseSession
                {
                    Id = Guid.NewGuid(),
                    SemesterId = semesterId,
                    TeamId = team.Id
                };
                db.DefenseSessions.Add(session);
            }

            session.CouncilCode = councilCode;
            session.Room = room;
            session.StartsAt = startsAt;
            session.EndsAt = endsAt;
            session.ChairId = chairId;
            session.SecretaryId = secretaryId;

            session.Committee.Clear();
            session.Committee.Add(new DefenseCommitteeMember
            {
                Id = Guid.NewGuid(),
                DefenseSessionId = session.Id,
                LecturerId = chairId,
                Role = CommitteeRole.Chair
            });
            session.Committee.Add(new DefenseCommitteeMember
            {
                Id = Guid.NewGuid(),
                DefenseSessionId = session.Id,
                LecturerId = secretaryId,
                Role = CommitteeRole.Secretary
            });
            if (memberId.HasValue && memberId.Value != Guid.Empty)
            {
                session.Committee.Add(new DefenseCommitteeMember
                {
                    Id = Guid.NewGuid(),
                    DefenseSessionId = session.Id,
                    LecturerId = memberId.Value,
                    Role = CommitteeRole.Member
                });
            }
        }

        db.AddAuditLog(this, "Lưu Hội đồng chấm đồ án", "DefenseCouncil", councilCode,
            $"Hội đồng={councilCode}; Phòng={room}; Thời gian={startsAt:dd/MM/yyyy HH:mm}–{endsAt:HH:mm}; Số nhóm={teamIds.Count}; Thành viên={string.Join(",", committeeIds)}");

        await db.SaveChangesAsync(ct);

        if (conflictWarnings.Count > 0)
        {
            TempData["Warning"] = $"Đã lưu {councilCode} ({teamIds.Count} nhóm). ⚠️ Lưu ý xung đột lợi ích: {string.Join("; ", conflictWarnings)}. Giáo vụ có thể đổi nhóm hoặc để GVHD chấm theo quy chế.";
        }
        else
        {
            TempData["Status"] = $"Đã lưu thành công {councilCode} ({teamIds.Count} nhóm) tại phòng {room}, không trùng lịch.";
        }

        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoAssignCouncils(
        Guid semesterId,
        int teamsPerCouncil = 4,
        bool avoidAdvisorConflict = true,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

        var semester = await db.Semesters.Include(s => s.CourseClasses)
            .FirstOrDefaultAsync(s => s.Id == semesterId && s.Kind == SemesterKind.Capstone, ct);
        if (semester == null || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();

        var department = await DepartmentScopeAsync();
        var allLecturers = (await users.GetUsersInRoleAsync("Lecturer"))
            .Where(person => person.IsActive && (department is null || person.Department == department))
            .ToList();

        if (allLecturers.Count < 2)
        {
            TempData["Error"] = "Cần ít nhất 2-3 giảng viên trong khoa để phân công hội đồng chấm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        // Get all Capstone teams with topic that are NOT yet assigned a valid council
        var unassignedTeams = await db.Teams
            .Include(t => t.Topic).ThenInclude(t => t!.Lecturer)
            .Include(t => t.DefenseSession)
            .Where(t => t.SemesterId == semesterId && t.TopicId != null 
                     && (t.DefenseSession == null || string.IsNullOrWhiteSpace(t.DefenseSession.Room)))
            .OrderBy(t => t.Topic!.Field)
            .ThenBy(t => t.Topic!.Title)
            .ToListAsync(ct);

        if (unassignedTeams.Count == 0)
        {
            TempData["Status"] = "Tất cả các nhóm đồ án trong đợt đã được phân công vào các Hội đồng chấm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        // Find existing council numbers to avoid code collision
        var existingCodes = await db.DefenseSessions.AsNoTracking()
            .Where(s => s.SemesterId == semesterId && !string.IsNullOrWhiteSpace(s.CouncilCode))
            .Select(s => s.CouncilCode)
            .Distinct()
            .ToListAsync(ct);

        int councilIndex = 1;
        while (existingCodes.Contains($"Hội đồng {councilIndex:D2}")) councilIndex++;

        // Base schedule date (defaulting to semester defense date or next Saturday)
        var baseDate = DateTimeOffset.Now.Date.AddDays(7);
        if (baseDate.DayOfWeek != DayOfWeek.Saturday)
        {
            baseDate = baseDate.AddDays(((int)DayOfWeek.Saturday - (int)baseDate.DayOfWeek + 7) % 7);
        }

        var morningStart = new DateTimeOffset(baseDate.Year, baseDate.Month, baseDate.Day, 8, 0, 0, TimeSpan.FromHours(7));
        var morningEnd = new DateTimeOffset(baseDate.Year, baseDate.Month, baseDate.Day, 11, 30, 0, TimeSpan.FromHours(7));
        var afternoonStart = new DateTimeOffset(baseDate.Year, baseDate.Month, baseDate.Day, 13, 30, 0, TimeSpan.FromHours(7));
        var afternoonEnd = new DateTimeOffset(baseDate.Year, baseDate.Month, baseDate.Day, 17, 0, 0, TimeSpan.FromHours(7));

        var defaultRooms = new[] { "P.301-A1", "P.302-A1", "P.303-A1", "P.401-A1", "P.402-A1" };

        // Current workload map
        var workloads = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(m => m.DefenseSession.SemesterId == semesterId)
            .GroupBy(m => m.LecturerId)
            .Select(g => new { LecturerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(item => item.LecturerId, item => item.Count, ct);

        // Chunk unassigned teams into batches of 3-5
        var batches = unassignedTeams.Chunk(Math.Clamp(teamsPerCouncil, 2, 6)).ToList();
        int createdCouncilsCount = 0;

        for (int i = 0; i < batches.Count; i++)
        {
            var batch = batches[i];
            var councilCode = $"Hội đồng {councilIndex++:D2}";

            // Determine time slot and room
            bool isAfternoon = (i % (defaultRooms.Length * 2)) >= defaultRooms.Length;
            var roomIndex = i % defaultRooms.Length;
            var room = defaultRooms[roomIndex];
            var startsAt = isAfternoon ? afternoonStart : morningStart;
            var endsAt = isAfternoon ? afternoonEnd : morningEnd;

            // Advisors of this batch
            var batchAdvisorIds = batch.Select(t => t.Topic!.LecturerId).Distinct().ToHashSet();

            // Candidate lecturers who are not already busy in this time slot
            var busyLecturerIds = await db.DefenseCommitteeMembers.AsNoTracking()
                .Where(m => m.DefenseSession.SemesterId == semesterId 
                         && m.DefenseSession.StartsAt < endsAt 
                         && m.DefenseSession.EndsAt > startsAt)
                .Select(m => m.LecturerId)
                .Distinct()
                .ToListAsync(ct);
            var busySet = busyLecturerIds.ToHashSet();

            var availableCandidates = allLecturers
                .Where(p => !busySet.Contains(p.Id))
                .ToList();

            // Prioritize candidates who are NOT advisors of this batch to prevent conflict of interest
            var nonConflictCandidates = availableCandidates
                .Where(p => !avoidAdvisorConflict || !batchAdvisorIds.Contains(p.Id))
                .ToList();

            // If not enough non-conflict candidates, fallback to available
            var pool = nonConflictCandidates.Count >= 2 ? nonConflictCandidates : availableCandidates;
            if (pool.Count < 2)
            {
                continue; // Skip if no available lecturers in this slot
            }

            // Pick 2-3 lecturers: Chair, Secretary, Member (if pool has >= 3)
            var batchFields = string.Join(" ", batch.Select(t => t.Topic!.Field + " " + t.Topic!.Title));
            var sortedPool = pool
                .OrderBy(p => ResearchFit(p.ResearchAreas, batchFields, ""))
                .ThenBy(p => workloads.GetValueOrDefault(p.Id))
                .ThenBy(p => p.FullName)
                .ToList();

            var chair = sortedPool[0];
            var secretary = sortedPool[1];
            AppUser? member = sortedPool.Count >= 3 ? sortedPool[2] : null;

            // Update workloads
            workloads[chair.Id] = workloads.GetValueOrDefault(chair.Id) + batch.Length;
            workloads[secretary.Id] = workloads.GetValueOrDefault(secretary.Id) + batch.Length;
            if (member != null) workloads[member.Id] = workloads.GetValueOrDefault(member.Id) + batch.Length;

            // Save sessions for all teams in batch
            foreach (var team in batch)
            {
                var session = team.DefenseSession;
                if (session == null)
                {
                    session = new DefenseSession
                    {
                        Id = Guid.NewGuid(),
                        SemesterId = semesterId,
                        TeamId = team.Id
                    };
                    db.DefenseSessions.Add(session);
                }

                session.CouncilCode = councilCode;
                session.Room = room;
                session.StartsAt = startsAt;
                session.EndsAt = endsAt;
                session.ChairId = chair.Id;
                session.SecretaryId = secretary.Id;

                session.Committee.Clear();
                session.Committee.Add(new DefenseCommitteeMember
                {
                    Id = Guid.NewGuid(),
                    DefenseSessionId = session.Id,
                    LecturerId = chair.Id,
                    Role = CommitteeRole.Chair
                });
                session.Committee.Add(new DefenseCommitteeMember
                {
                    Id = Guid.NewGuid(),
                    DefenseSessionId = session.Id,
                    LecturerId = secretary.Id,
                    Role = CommitteeRole.Secretary
                });
                if (member != null)
                {
                    session.Committee.Add(new DefenseCommitteeMember
                    {
                        Id = Guid.NewGuid(),
                        DefenseSessionId = session.Id,
                        LecturerId = member.Id,
                        Role = CommitteeRole.Member
                    });
                }
            }

            createdCouncilsCount++;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        db.AddAuditLog(this, "Tự động phân công Hội đồng chấm đồ án", "DefenseCouncils", semesterId.ToString(),
            $"Tạo={createdCouncilsCount} hội đồng; Tổng số nhóm={unassignedTeams.Count}; Tránh xung đột={avoidAdvisorConflict}");

        TempData["Status"] = $"Đã tự động lập {createdCouncilsCount} Hội đồng chấm đồ án cho {unassignedTeams.Count} nhóm sinh viên (cân bằng tải, đúng chuyên môn và tránh trùng lịch).";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveCouncil(Guid semesterId, string councilCode, CancellationToken ct)
    {
        var sessions = await db.DefenseSessions
            .Where(s => s.SemesterId == semesterId && s.CouncilCode == councilCode)
            .ToListAsync(ct);

        foreach (var s in sessions)
        {
            db.DefenseSessions.Remove(s);
        }

        await db.SaveChangesAsync(ct);
        TempData["Status"] = $"Đã giải tán {councilCode}. Các nhóm sinh viên đã được chuyển về danh sách chưa xếp hội đồng.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveTeamFromCouncil(Guid semesterId, Guid teamId, CancellationToken ct)
    {
        var session = await db.DefenseSessions.FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
        if (session != null)
        {
            db.DefenseSessions.Remove(session);
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Đã đưa nhóm về danh sách chưa phân công hội đồng.";
        }
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMinutes(Guid teamId, string minutes, CancellationToken ct)
    {
        var session = await db.DefenseSessions.FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
        if (session is null || await db.Semesters.AnyAsync(x => x.Id == session.SemesterId && (!x.IsActive || x.IsArchived), ct)
            || !await CanAccessSemesterAsync(db, session.SemesterId, ct)) return NotFound();
        session.Minutes = (minutes ?? "").Trim();
        db.AddAuditLog(this, "Cập nhật biên bản bảo vệ", "DefenseSession", session.Id.ToString(), $"Độ dài nội dung={session.Minutes.Length} ký tự");
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã lưu nhận xét và kết luận bảo vệ của nhóm.";
        return RedirectToAction(nameof(Index), new { semesterId = session.SemesterId });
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
                    CommitteeRole.Chair => "Chủ tịch hội đồng",
                    CommitteeRole.Secretary => "Thư ký hội đồng",
                    _ => "Ủy viên"
                })).ToList() ?? new List<DefenseCommitteePerson>(),
            session?.Minutes ?? "");

        ViewData["Title"] = "Biên bản chấm bảo vệ đồ án";
        return View("Minutes", page);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCommittee(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == semesterId && item.Kind == SemesterKind.Capstone, ct);
        if (semester is null || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();

        var sessions = await db.DefenseSessions.AsNoTracking()
            .Where(item => item.SemesterId == semesterId && !string.IsNullOrWhiteSpace(item.Room))
            .Include(item => item.Committee).ThenInclude(member => member.Lecturer)
            .OrderBy(item => item.CouncilCode).ThenBy(item => item.StartsAt).ToListAsync(ct);

        var teamIds = sessions.Select(item => item.TeamId).ToHashSet();
        var teams = await db.Teams.AsNoTracking().Where(item => teamIds.Contains(item.Id))
            .Include(item => item.Topic).ThenInclude(topic => topic!.Lecturer)
            .Include(item => item.Members).ThenInclude(member => member.Student)
            .ToDictionaryAsync(item => item.Id, ct);

        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Hội đồng", "Thời gian", "Phòng", "Giảng viên chấm", "Vai trò", "Tên nhóm", "Tên đề tài", "GV Hướng dẫn", "Mã SV", "Sinh viên thực hiện" }
        };

        foreach (var session in sessions)
        {
            if (!teams.TryGetValue(session.TeamId, out var team)) continue;
            var students = team.Members.OrderBy(member => member.Student.FullName, StringComparer.Ordinal).ToList();
            var committeeStr = string.Join(", ", session.Committee.OrderBy(c => c.Role).Select(c => $"{c.Lecturer.FullName} ({(c.Role == CommitteeRole.Chair ? "Chủ tịch" : c.Role == CommitteeRole.Secretary ? "Thư ký" : "Ủy viên")})"));

            foreach (var student in students)
            {
                rows.Add(new[]
                {
                    session.CouncilCode,
                    $"{session.StartsAt.ToLocalTime():dd/MM/yyyy HH:mm}–{session.EndsAt.ToLocalTime():HH:mm}",
                    session.Room,
                    committeeStr,
                    "Thành viên",
                    team.Name,
                    team.Topic?.Title ?? "",
                    team.Topic?.Lecturer.FullName ?? "",
                    student.Student.StudentCode ?? "",
                    student.Student.FullName
                });
            }
        }

        var bytes = SimpleXlsxExporter.Create(("Lịch bảo vệ đồ án", (IReadOnlyList<IReadOnlyList<string>>)rows));
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Xuất danh sách hội đồng",
            EntityType = "Đợt đồ án", EntityId = semesterId.ToString(),
            Details = $"Đợt={semester.Name}; số phiên bảo vệ={sessions.Count}; định dạng=Excel",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"lich-hoi-dong-bao-ve-{semester.AcademicYear}.xlsx");
    }

    private static int ResearchFit(string? researchAreas, string field, string title)
    {
        if (string.IsNullOrWhiteSpace(researchAreas)) return 1;
        var terms = (field + " " + title).Split(new[] { ' ', ',', ';', '/', '-' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return researchAreas.Split(new[] { ' ', ',', ';', '/', '-' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Count(terms.Contains) == 0 ? 1 : 0;
    }
}
