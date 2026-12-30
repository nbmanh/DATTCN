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
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class TeamsController(AppDbContext db, UserManager<AppUser> userManager) : Controller
{
    public async Task<IActionResult> Index(string? major, string? cohort, string? courseName, Guid? semesterId, Guid? courseClassId, string? q, string? topicStatus, CancellationToken cancellationToken)
    {
        SetPage("Quản lý nhóm sinh viên");
        var lecturerId = User.GetUserId();
        var accessibleClasses = await db.CourseClasses.AsNoTracking().Include(item => item.Semester)
            .Where(item => item.LecturerId == lecturerId
                && item.Semester.Kind == SemesterKind.Capstone
                && !item.Semester.CourseName.Contains("chuyên ngành")
                && !item.Semester.CourseName.Contains("tốt nghiệp")
                && !item.Semester.CourseName.Contains("thực tập")
                && (!semesterId.HasValue || item.SemesterId == semesterId.Value))
            .OrderBy(item => item.Semester.AcademicYear).ThenBy(item => item.Code).ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);
        ViewBag.Majors = accessibleClasses.Select(c => string.IsNullOrWhiteSpace(c.Semester.Major) ? "Chung" : c.Semester.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = accessibleClasses.Select(c => string.IsNullOrWhiteSpace(c.Semester.CohortName) ? "Chung" : c.Semester.CohortName).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.CourseNames = accessibleClasses.Select(c => c.Semester.CourseName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).ToList();
        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedCourseName = courseName;
        if (courseClassId.HasValue && !accessibleClasses.Any(item => item.Id == courseClassId.Value)) courseClassId = null;
        ViewBag.CourseClasses = accessibleClasses.Select(item => new SelectListItem(
            $"{item.Semester.Name} · {item.Code ?? item.Name}", item.Id.ToString(), item.Id == courseClassId)).ToList();
        ViewBag.FilterQuery = q?.Trim();
        ViewBag.SelectedTopicStatus = topicStatus;
        ViewBag.FilterSemesterId = semesterId;
        var teamsQuery = db.Teams.AsNoTracking()
            .Include(item => item.Topic).ThenInclude(item => item!.Semester)
            .Include(item => item.Semester)
            .Include(item => item.Leader)
            .Include(item => item.Members).ThenInclude(item => item.Student)
            .Where(item => item.Semester.Kind == SemesterKind.Capstone
                && !item.Semester.CourseName.Contains("chuyên ngành")
                && !item.Semester.CourseName.Contains("tốt nghiệp")
                && !item.Semester.CourseName.Contains("thực tập")
                && (
                item.Semester.LecturerId == lecturerId
                || (item.Topic != null && item.Topic.LecturerId == lecturerId)
                || item.Members.Any(m => db.SemesterStudentRecords.Any(r => r.SemesterId == item.SemesterId && r.StudentId == m.StudentId && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId))))
            ) && (!semesterId.HasValue || item.SemesterId == semesterId.Value));

        if (!string.IsNullOrWhiteSpace(major))
            teamsQuery = teamsQuery.Where(item => (string.IsNullOrWhiteSpace(item.Semester.Major) ? "Chung" : item.Semester.Major) == major.Trim());
        if (!string.IsNullOrWhiteSpace(cohort))
            teamsQuery = teamsQuery.Where(item => (string.IsNullOrWhiteSpace(item.Semester.CohortName) ? "Chung" : item.Semester.CohortName) == cohort.Trim());
        if (!string.IsNullOrWhiteSpace(courseName))
            teamsQuery = teamsQuery.Where(item => item.Semester.CourseName == courseName.Trim());

        if (courseClassId.HasValue)
        {
            teamsQuery = teamsQuery.Where(item => item.Members.Any(m => db.SemesterStudentRecords.Any(r => r.SemesterId == item.SemesterId && r.StudentId == m.StudentId && r.CourseClassId == courseClassId.Value)));
        }

        if (topicStatus == "assigned") teamsQuery = teamsQuery.Where(item => item.TopicId != null);
        else if (topicStatus == "unassigned") teamsQuery = teamsQuery.Where(item => item.TopicId == null);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var search = q.Trim();
            teamsQuery = teamsQuery.Where(item => item.Name.Contains(search)
                || (item.Topic != null && item.Topic.Title.Contains(search))
                || item.Members.Any(member => member.Student.FullName.Contains(search)
                    || (member.Student.StudentCode != null && member.Student.StudentCode.Contains(search))));
        }

        var teams = await teamsQuery
            .OrderBy(item => item.Topic!.Semester.Name)
            .ThenBy(item => item.Topic!.Title)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);
        ViewBag.SelectedCourseClassId = courseClassId;
        ViewBag.Students = (await userManager.GetUsersInRoleAsync("Student"))
            .Where(student => student.IsActive)
            .OrderBy(student => student.FullName)
            .ToList();
        var semesters = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone
                && (item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"))
                && (item.LecturerId == lecturerId
                || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                || item.CourseClasses.Any(cc => cc.LecturerId == lecturerId)))
            .OrderByDescending(item => item.AcademicYear)
            .ThenByDescending(item => item.Name)
            .ThenBy(item => item.CourseName)
            .ThenBy(item => item.CohortName)
            .ToListAsync(cancellationToken);
        ViewBag.Semesters = semesters;

        var activeSemester = semesters.FirstOrDefault(s => s.IsActive && !s.IsArchived) ?? semesters.FirstOrDefault();
        var effectiveSemesterId = semesterId ?? activeSemester?.Id;
        ViewBag.SelectedSemesterId = effectiveSemesterId;

        var selectedSemester = effectiveSemesterId.HasValue
            ? await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == effectiveSemesterId.Value
                && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId) || item.CourseClasses.Any(cc => cc.LecturerId == lecturerId)), cancellationToken)
            : null;
        ViewBag.HasExplicitSemesterSelection = semesterId.HasValue && selectedSemester is not null;
        ViewBag.SelectedCourseLabel = selectedSemester is null
            ? null
            : $"{selectedSemester.CohortName} · {selectedSemester.CourseName} · {selectedSemester.Name} · {selectedSemester.AcademicYear}";
        ViewBag.CanRandomize = selectedSemester is { IsActive: true, IsArchived: false }
            && !await db.MatchingRuns.AnyAsync(item => item.SemesterId == selectedSemester.Id, cancellationToken);
        ViewBag.CanImportGroups = ViewBag.CanRandomize;
        ViewBag.RosterCount = selectedSemester is null ? 0 : await db.SemesterStudentRecords.CountAsync(item => item.SemesterId == selectedSemester.Id, cancellationToken);
        ViewBag.GroupedCount = selectedSemester is null ? 0 : await db.TeamMembers.Where(item => item.SemesterId == selectedSemester.Id)
            .Select(item => item.StudentId).Distinct().CountAsync(cancellationToken);

        var myCourseClasses = selectedSemester is null
            ? new List<CourseClass>()
            : await db.CourseClasses.AsNoTracking()
                .Include(cc => cc.Semester)
                .Where(cc => cc.SemesterId == selectedSemester.Id && cc.LecturerId == lecturerId)
                .OrderBy(cc => cc.Name)
                .ToListAsync(cancellationToken);
        ViewBag.MyCourseClasses = myCourseClasses;
        ViewBag.CanRandomizeAcrossClasses = myCourseClasses.Count > 1
            && myCourseClasses.Select(item => (item.MinTeamSize, item.MaxTeamSize, item.IsTeamSizeFixed, item.AllowSolo)).Distinct().Count() == 1;

        var myClassIds = myCourseClasses.Select(c => c.Id).ToList();
        var classRecords = selectedSemester is null ? new List<SemesterStudentRecord>()
            : await db.SemesterStudentRecords.AsNoTracking()
                .Where(r => r.SemesterId == selectedSemester.Id && r.CourseClassId != null && myClassIds.Contains(r.CourseClassId.Value))
                .ToListAsync(cancellationToken);

        var groupedStudentIds = selectedSemester is null ? new HashSet<Guid>()
            : (await db.TeamMembers.AsNoTracking()
                .Where(m => m.SemesterId == selectedSemester.Id)
                .Select(m => m.StudentId)
                .ToListAsync(cancellationToken)).ToHashSet();

        var classStats = myCourseClasses.ToDictionary(
            c => c.Id,
            c => new {
                Total = classRecords.Count(r => r.CourseClassId == c.Id),
                Grouped = classRecords.Count(r => r.CourseClassId == c.Id && groupedStudentIds.Contains(r.StudentId)),
                Ungrouped = classRecords.Count(r => r.CourseClassId == c.Id && !groupedStudentIds.Contains(r.StudentId))
            }
        );
        ViewBag.ClassStats = classStats;

        var memberStudentIds = teams.SelectMany(t => t.Members.Select(m => m.StudentId)).Distinct().ToList();
        var studentClassMap = selectedSemester is null
            ? new Dictionary<Guid, string>()
            : await db.SemesterStudentRecords.AsNoTracking()
                .Where(r => r.SemesterId == selectedSemester.Id && memberStudentIds.Contains(r.StudentId))
                .Include(r => r.CourseClass)
                .ToDictionaryAsync(r => r.StudentId, r => r.CourseClass?.Name ?? r.CourseClass?.Code ?? "Lớp chung", cancellationToken);

        ViewBag.StudentClassMap = studentClassMap;

        var teamClassesMap = new Dictionary<Guid, List<string>>();
        var crossClassTeamIds = new HashSet<Guid>();
        foreach (var t in teams)
        {
            var classes = t.Members
                .Select(m => studentClassMap.GetValueOrDefault(m.StudentId))
                .Where(c => !string.IsNullOrEmpty(c) && c != "Lớp chung")
                .Select(c => c!)
                .Distinct()
                .ToList();
            teamClassesMap[t.Id] = classes;
            if (classes.Count > 1)
            {
                crossClassTeamIds.Add(t.Id);
            }
            else if (courseClassId.HasValue && classes.Count == 1)
            {
                var selectedClassName = myCourseClasses.FirstOrDefault(x => x.Id == courseClassId.Value)?.Name;
                if (!string.IsNullOrEmpty(selectedClassName) && !classes.Contains(selectedClassName))
                {
                    crossClassTeamIds.Add(t.Id);
                }
            }
        }
        ViewBag.TeamClassesMap = teamClassesMap;
        ViewBag.CrossClassTeamIds = crossClassTeamIds;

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
                && (item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"))
                && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), cancellationToken);
        if (semester is null || !semester.IsActive)
            ModelState.AddModelError(nameof(model.SemesterId), "Hãy chọn một đợt đồ án đang được phân công và mở.");
        else if (!semester.AllowsGroups())
            ModelState.AddModelError(nameof(model.SemesterId), "Học phần này không tổ chức nhóm.");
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
        else if (semester is not null && leader is not null
            && await AssignedLecturerIdAsync(semester.Id, leader.Id, cancellationToken) != lecturerId)
            ModelState.AddModelError(nameof(model.StudentId), "Sinh viên chưa được phân công cho bạn hướng dẫn.");
        else if (semester is not null && leader is not null && await db.TeamMembers.AnyAsync(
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
    public async Task<IActionResult> Randomize(Guid semesterId, Guid? courseClassId, int maxMembersPerGroup, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId
            && item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
            && (item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"))
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId) || item.CourseClasses.Any(cc => cc.LecturerId == lecturerId)), ct);
        if (semester is null) return NotFound();
        if (maxMembersPerGroup is < 2 or > 15)
        {
            TempData["Error"] = "Sĩ số mỗi nhóm phải từ 2 đến 15 sinh viên.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        if (await db.MatchingRuns.AnyAsync(item => item.SemesterId == semesterId, ct))
        {
            TempData["Error"] = "Đợt đã chạy ghép đề tài; không thể chia lại nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        CourseClass? targetClass = null;
        if (courseClassId.HasValue)
        {
            targetClass = await db.CourseClasses.FirstOrDefaultAsync(cc => cc.Id == courseClassId.Value && cc.SemesterId == semesterId && cc.LecturerId == lecturerId, ct);
            if (targetClass is null)
            {
                TempData["Error"] = "Không tìm thấy lớp học phần được phân công.";
                return RedirectToAction(nameof(Index), new { semesterId });
            }
            maxMembersPerGroup = targetClass.MaxTeamSize;
        }
        else
        {
            var classRules = await db.CourseClasses.AsNoTracking()
                .Where(item => item.SemesterId == semesterId && item.LecturerId == lecturerId)
                .Select(item => new { item.MinTeamSize, item.MaxTeamSize, item.IsTeamSizeFixed, item.AllowSolo })
                .Distinct().ToListAsync(ct);
            if (classRules.Count > 1 || classRules.Count == 1 && (classRules[0].IsTeamSizeFixed
                    ? maxMembersPerGroup != classRules[0].MaxTeamSize
                    : maxMembersPerGroup < classRules[0].MinTeamSize || maxMembersPerGroup > classRules[0].MaxTeamSize))
            {
                TempData["Error"] = "Các lớp có quy định sĩ số khác nhau. Hãy chia từng lớp hoặc lập nhóm thủ công.";
                return RedirectToAction(nameof(Index), new { semesterId });
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var rosterQuery = db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId);
        if (targetClass is not null)
        {
            rosterQuery = rosterQuery.Where(item => item.CourseClassId == targetClass.Id);
        }
        else
        {
            rosterQuery = rosterQuery.Where(item => item.LecturerId == lecturerId
                || (item.CourseClass != null && item.CourseClass.LecturerId == lecturerId)
                || (item.LecturerId == null && item.CourseClass == null && semester.LecturerId == lecturerId));
        }

        var rosterIds = await rosterQuery.Select(item => item.StudentId).Distinct().ToListAsync(ct);
        var groupedIds = await db.TeamMembers.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Select(item => item.StudentId).Distinct().ToListAsync(ct);
        var studentsInRole = await userManager.GetUsersInRoleAsync("Student");
        var studentLookup = studentsInRole.Where(item => rosterIds.Contains(item.Id) && !groupedIds.Contains(item.Id) && item.IsActive)
            .ToDictionary(item => item.Id);
        var students = studentLookup.Values
            .Where(student => (!semester.MinimumGpa.HasValue || student.GPA.HasValue && student.GPA.Value >= semester.MinimumGpa.Value)
                && (!semester.MinimumCredits.HasValue || student.CompletedCredits.HasValue && student.CompletedCredits.Value >= semester.MinimumCredits.Value)
                && (string.IsNullOrWhiteSpace(semester.Department) || string.Equals(student.Department, semester.Department, StringComparison.OrdinalIgnoreCase))
                && (semester.AllowsGroups() || string.IsNullOrWhiteSpace(semester.Major) || string.Equals(student.Major, semester.Major, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(student => student.Id).ToList();

        if (students.Count == 0)
        {
            var className = targetClass?.Name ?? "các lớp của bạn";
            TempData["Error"] = groupedIds.Count > 0
                ? $"Không còn sinh viên chưa có nhóm trong {className} để chia."
                : $"Chưa có sinh viên đủ điều kiện trong danh sách {className}.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var minimumGroupSize = targetClass?.AllowSolo == true ? 1 : targetClass?.MinTeamSize ?? 1;
        var fixedGroupSize = targetClass is { IsTeamSizeFixed: true } ? targetClass.MaxTeamSize : (int?)null;
        if (targetClass is null)
        {
            var sharedRule = await db.CourseClasses.AsNoTracking()
                .Where(item => item.SemesterId == semesterId && item.LecturerId == lecturerId)
                .Select(item => new { item.MinTeamSize, item.MaxTeamSize, item.IsTeamSizeFixed, item.AllowSolo })
                .FirstOrDefaultAsync(ct);
            if (sharedRule is not null)
            {
                minimumGroupSize = sharedRule.AllowSolo ? 1 : sharedRule.MinTeamSize;
                if (sharedRule.IsTeamSizeFixed) fixedGroupSize = sharedRule.MaxTeamSize;
            }
        }
        if (fixedGroupSize.HasValue && students.Count % fixedGroupSize.Value != 0)
        {
            TempData["Error"] = $"Còn {students.Count} sinh viên chưa ghép; sĩ số cố định là {fixedGroupSize.Value}. Hãy điều chỉnh danh sách để chia đủ nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        var lastGroupSize = students.Count % maxMembersPerGroup;
        if (!fixedGroupSize.HasValue && lastGroupSize > 0 && lastGroupSize < minimumGroupSize)
        {
            TempData["Error"] = $"Còn {lastGroupSize} sinh viên ở nhóm cuối, chưa đạt sĩ số tối thiểu {minimumGroupSize}. Hãy điều chỉnh sĩ số nhóm hoặc danh sách sinh viên.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        for (var index = students.Count - 1; index > 0; index--)
        {
            var swapIndex = RandomNumberGenerator.GetInt32(index + 1);
            (students[index], students[swapIndex]) = (students[swapIndex], students[index]);
        }

        var prefix = targetClass is not null ? $"{targetClass.Name} - Nhóm" : "Nhóm chia ngẫu nhiên";
        var currentTeamCount = await db.Teams.CountAsync(item => item.SemesterId == semesterId && item.Name.StartsWith(prefix), ct);
        var createdTeams = 0;
        for (var start = 0; start < students.Count; start += maxMembersPerGroup)
        {
            var members = students.Skip(start).Take(maxMembersPerGroup).ToList();
            var team = new Team
            {
                Id = Guid.NewGuid(), Name = $"{prefix} {currentTeamCount + createdTeams + 1:00}",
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

        db.AddAuditLog(this, "Chia nhóm ngẫu nhiên theo lớp học phần", "CourseClass", (targetClass?.Id ?? semesterId).ToString(),
            $"Lớp={targetClass?.Name ?? "Tất cả"}; số SV={students.Count}; số nhóm={createdTeams}; sĩ số/nhóm={maxMembersPerGroup}");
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
        var targetName = targetClass is not null ? $"lớp {targetClass.Name}" : "các lớp bạn phụ trách";
        TempData["Status"] = $"Đã chia ngẫu nhiên {students.Count} sinh viên {targetName} thành {createdTeams} nhóm ({maxMembersPerGroup} bạn/nhóm). Cài đặt sĩ số đã được lưu.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpGet]
    public async Task<IActionResult> GroupExcelTemplate(Guid semesterId, CancellationToken ct)
    {
        if (!await CanManageSemesterAsync(semesterId, ct)) return NotFound();
        IReadOnlyList<IReadOnlyList<string>> rows = new IReadOnlyList<string>[]
        {
            new[] { "TenNhom", "MaSV", "TenDeTai" },
            new[] { "Nhóm 01", "SV001;SV002", "Tên đề tài nếu đã được duyệt" }
        };
        return File(SimpleXlsxExporter.Create(("Nhom", rows)),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Mau-nhom-sinh-vien.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> ImportGroupsExcel(Guid semesterId, IFormFile? file, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId
            && item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
            && (item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"))
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                || item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId)), ct);
        if (semester is null) return NotFound();
        if (await db.MatchingRuns.AnyAsync(item => item.SemesterId == semesterId, ct))
        {
            TempData["Error"] = "Đợt đã chạy ghép; không thể nhập nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        if (file is null || file.Length is <= 0 or > 5 * 1024 * 1024
            || !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Chọn file Excel .xlsx không vượt quá 5 MB.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        XlsxTable table;
        try
        {
            await using var stream = file.OpenReadStream();
            table = XlsxTableReader.Read(stream);
        }
        catch
        {
            TempData["Error"] = "Không đọc được file Excel. Hãy tải mẫu và nhập lại dữ liệu.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        var nameColumn = table.FindHeader("TenNhom", "TeamName", "GroupName");
        var codesColumn = table.FindHeader("MaSV", "StudentCodes", "StudentCode");
        var topicColumn = table.FindHeader("TenDeTai", "TopicTitle", "Topic");
        if (nameColumn < 0 || codesColumn < 0)
        {
            TempData["Error"] = "File cần có các cột TenNhom và MaSV theo mẫu.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var studentRoleIds = (await userManager.GetUsersInRoleAsync("Student"))
            .Where(student => student.IsActive).Select(student => student.Id).ToArray();
        var students = await db.Users.AsNoTracking().Include(student => student.StudentProfile)
            .Where(student => studentRoleIds.Contains(student.Id) && student.IsActive)
            .ToListAsync(ct);
        var studentsByCode = students
            .SelectMany(student => new[] { student.StudentProfile?.StudentCode, student.UserName }
                .Where(code => !string.IsNullOrWhiteSpace(code)).Select(code => (Code: code!, Student: student)))
            .GroupBy(entry => entry.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Student, StringComparer.OrdinalIgnoreCase);
        var records = await db.SemesterStudentRecords.AsNoTracking()
            .Where(record => record.SemesterId == semesterId)
            .Select(record => new { record.StudentId, record.CourseClassId, record.LecturerId, ClassLecturerId = record.CourseClass == null ? null : record.CourseClass.LecturerId })
            .ToListAsync(ct);
        var roster = records.ToDictionary(record => record.StudentId, record => record.CourseClassId);
        var memberAdvisorIds = records.ToDictionary(record => record.StudentId, record => record.LecturerId ?? record.ClassLecturerId ?? semester.LecturerId);
        var existingMemberIds = (await db.TeamMembers.AsNoTracking()
            .Where(member => member.SemesterId == semesterId).Select(member => member.StudentId).ToListAsync(ct)).ToHashSet();
        var classRules = await db.CourseClasses.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .ToDictionaryAsync(item => item.Id, ct);
        var openTopics = await db.Topics.Where(topic => topic.SemesterId == semesterId && topic.LecturerId == lecturerId && topic.Status == TopicStatus.Open)
            .ToListAsync(ct);
        var existingNames = (await db.Teams.AsNoTracking().Where(team => team.SemesterId == semesterId)
            .Select(team => team.Name).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var importedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var reservedStudentIds = new HashSet<Guid>();
        var teamsToCreate = new List<(Team Team, List<AppUser> Members, Topic? Topic)>();
        var errors = new List<string>();

        var rowNumber = 1;
        foreach (var row in table.Rows)
        {
            rowNumber++;
            var name = row.GetValueOrDefault(nameColumn, "").Trim();
            var codes = row.GetValueOrDefault(codesColumn, "").Split([';', ',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var topicTitle = topicColumn < 0 ? "" : row.GetValueOrDefault(topicColumn, "").Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 150 || codes.Length == 0 || codes.Length > 15)
            {
                errors.Add($"Dòng {rowNumber}: cần tên nhóm và từ 1 đến 15 mã sinh viên.");
                continue;
            }
            if (existingNames.Contains(name) || !importedNames.Add(name))
            {
                errors.Add($"Dòng {rowNumber}: tên nhóm '{name}' bị trùng.");
                continue;
            }
            if (codes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != codes.Length)
            {
                errors.Add($"Dòng {rowNumber}: mã sinh viên bị lặp trong nhóm.");
                continue;
            }
            var members = new List<AppUser>();
            foreach (var code in codes)
            {
                if (!studentsByCode.TryGetValue(code, out var student) || !roster.ContainsKey(student.Id)
                    || existingMemberIds.Contains(student.Id) || !reservedStudentIds.Add(student.Id))
                {
                    errors.Add($"Dòng {rowNumber}: sinh viên '{code}' không có trong danh sách, hoặc đã thuộc nhóm khác.");
                    break;
                }
                if (!await IsEligibleForSemesterAsync(student, semester, ct))
                {
                    errors.Add($"Dòng {rowNumber}: sinh viên '{code}' không đủ điều kiện của đợt.");
                    break;
                }
                members.Add(student);
            }
            if (members.Count != codes.Length) continue;

            var classIds = members.Select(member => roster[member.Id]).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            if (!semester.AllowsGroups() && classIds.Count > 1)
            {
                errors.Add($"Dòng {rowNumber}: các thành viên phải cùng một lớp học phần.");
                continue;
            }
            var memberClasses = classIds.Select(id => classRules.GetValueOrDefault(id)).Where(item => item is not null).ToList();
            var courseClass = memberClasses.FirstOrDefault();
            if (members.Any(member => memberAdvisorIds.GetValueOrDefault(member.Id) != lecturerId))
            {
                errors.Add($"Dòng {rowNumber}: toàn bộ thành viên phải được phân công cho bạn hướng dẫn.");
                continue;
            }
            var topic = string.IsNullOrWhiteSpace(topicTitle) ? null : openTopics.FirstOrDefault(item =>
                string.Equals(item.Title, topicTitle, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(topicTitle) && topic is null)
            {
                errors.Add($"Dòng {rowNumber}: không tìm thấy đề tài đang mở '{topicTitle}'.");
                continue;
            }
            if (topic is not null && await db.Teams.CountAsync(team => team.TopicId == topic.Id, ct)
                + teamsToCreate.Count(entry => entry.Topic?.Id == topic.Id) >= topic.MaxTeams)
            {
                errors.Add($"Dòng {rowNumber}: đề tài '{topic.Title}' đã đủ số nhóm.");
                continue;
            }
            var topicSizeInvalid = topic is not null && (topic.IsTeamSizeFixed
                ? members.Count != topic.MaxMembersPerTeam
                : members.Count < topic.MinMembersPerTeam || members.Count > topic.MaxMembersPerTeam);
            var fixedClassSizes = memberClasses.Where(item => item!.IsTeamSizeFixed).Select(item => item!.MaxTeamSize).Distinct().ToList();
            var minClassSize = memberClasses.Where(item => !item!.AllowSolo).Select(item => item!.MinTeamSize).DefaultIfEmpty(1).Max();
            var maxClassSize = memberClasses.Select(item => item!.MaxTeamSize).DefaultIfEmpty(15).Min();
            var classSizeInvalid = fixedClassSizes.Count > 1
                || fixedClassSizes.Count == 1 && members.Count != fixedClassSizes[0]
                || fixedClassSizes.Count == 0 && (members.Count < minClassSize || members.Count > maxClassSize);
            var invalidSize = topicSizeInvalid || classSizeInvalid;
            if (invalidSize)
            {
                errors.Add($"Dòng {rowNumber}: số thành viên không đúng quy mô đã cài cho đề tài/lớp.");
                continue;
            }

            teamsToCreate.Add((new Team
            {
                Id = Guid.NewGuid(), Name = name, InviteCode = InviteCodes.New(), SemesterId = semesterId,
                TopicId = topic?.Id, LeaderId = members[0].Id, FormationMode = TeamFormationMode.LecturerManual,
                CreatedAt = DateTimeOffset.UtcNow
            }, members, topic));
        }

        if (errors.Count > 0 || teamsToCreate.Count == 0)
        {
            TempData["Error"] = errors.Count > 0 ? string.Join(" ", errors.Take(4))
                : "File không có nhóm hợp lệ để nhập.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        foreach (var entry in teamsToCreate)
        {
            db.Teams.Add(entry.Team);
            foreach (var member in entry.Members)
                db.TeamMembers.Add(new TeamMember { TeamId = entry.Team.Id, StudentId = member.Id, SemesterId = semesterId, JoinedAt = DateTimeOffset.UtcNow });
        }
        foreach (var topic in teamsToCreate.Where(entry => entry.Topic is not null).Select(entry => entry.Topic!).DistinctBy(topic => topic.Id))
            topic.CurrentTeams = await db.Teams.CountAsync(team => team.TopicId == topic.Id, ct)
                + teamsToCreate.Count(entry => entry.Topic?.Id == topic.Id);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Đã nhập {teamsToCreate.Count} nhóm.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    private Task<bool> CanManageSemesterAsync(Guid semesterId, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        return db.Semesters.AnyAsync(item => item.Id == semesterId && item.Kind == SemesterKind.Capstone
            && (item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"))
            && item.IsActive && !item.IsArchived
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                || item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId)), ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateClassTeamRule(
        Guid semesterId,
        Guid courseClassId,
        string ruleMode,
        int? teamSize,
        CancellationToken ct)
    {
        if (!await CanManageSemesterAsync(semesterId, ct)) return NotFound();
        var lecturerId = User.GetUserId();
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(
            cc => cc.Id == courseClassId && cc.SemesterId == semesterId && cc.LecturerId == lecturerId, ct);
        if (courseClass is null) return NotFound();

        if (string.Equals(ruleMode, "team", StringComparison.OrdinalIgnoreCase))
        {
            var size = teamSize is >= 2 and <= 15 ? teamSize.Value : 3;
            courseClass.AllowSolo = false;
            courseClass.IsTeamSizeFixed = true;
            courseClass.MinTeamSize = size;
            courseClass.MaxTeamSize = size;
            TempData["Status"] = $"Đã cập nhật lớp {courseClass.Name}: Hình thức đồ án theo nhóm, {size} sinh viên/nhóm.";
        }
        else
        {
            // Tùy chọn: không cần nhập số lượng, có thể làm cá nhân hoặc theo nhóm
            courseClass.AllowSolo = true;
            courseClass.IsTeamSizeFixed = false;
            courseClass.MinTeamSize = 1;
            courseClass.MaxTeamSize = 10;
            TempData["Status"] = $"Đã cập nhật lớp {courseClass.Name}: Hình thức tùy chọn (có thể làm cá nhân hoặc theo nhóm).";
        }

        courseClass.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateClassTeamSize(Guid semesterId, Guid courseClassId, int maxTeamSize, bool allowSolo, CancellationToken ct)
    {
        var mode = allowSolo ? "flexible" : "team";
        return await UpdateClassTeamRule(semesterId, courseClassId, mode, maxTeamSize, ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStudentSolo(Guid semesterId, Guid studentId, bool allowSolo, CancellationToken ct)
    {
        if (!await CanManageSemesterAsync(semesterId, ct)) return NotFound();
        var lecturerId = User.GetUserId();
        var record = await db.SemesterStudentRecords
            .Include(r => r.Student)
            .FirstOrDefaultAsync(r => r.SemesterId == semesterId && r.StudentId == studentId
                && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId)), ct);
        if (record is null) return NotFound();

        record.AllowSolo = allowSolo;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        TempData["Status"] = $"Đã {(allowSolo ? "cấp quyền" : "hủy quyền")} làm đồ án cá nhân (1 người) cho sinh viên {record.Student.FullName}.";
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
        if (!team.Semester.AllowsGroups()) return NotFound();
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
        if (!team.Semester.AllowsGroups())
        {
            TempData["Error"] = "Học phần này không tổ chức nhóm.";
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
        if (!team.Semester.AllowsGroups())
        {
            TempData["Error"] = "Học phần này không tổ chức nhóm.";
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
        if (await AssignedLecturerIdAsync(team.SemesterId, studentId, cancellationToken) != User.GetUserId())
        {
            TempData["Error"] = "Sinh viên chưa được phân công cho bạn hướng dẫn.";
            return RedirectToAction(nameof(Index));
        }
        var members = await db.TeamMembers.Where(item => item.TeamId == id).ToListAsync(cancellationToken);
        var memberAdvisorIds = await db.SemesterStudentRecords.AsNoTracking()
            .Where(item => item.SemesterId == team.SemesterId && members.Select(member => member.StudentId).Contains(item.StudentId))
            .Select(item => item.LecturerId ?? item.CourseClass!.LecturerId ?? item.Semester.LecturerId)
            .ToListAsync(cancellationToken);
        if (memberAdvisorIds.Any(advisorId => advisorId != User.GetUserId()))
        {
            TempData["Error"] = "Nhóm hiện có sinh viên chưa được phân công cho bạn hướng dẫn.";
            return RedirectToAction(nameof(Index));
        }
        var teamMemberIds = members.Select(member => member.StudentId).Append(studentId).ToArray();
        var classMaxSizes = await db.SemesterStudentRecords.AsNoTracking()
            .Where(item => item.SemesterId == team.SemesterId && teamMemberIds.Contains(item.StudentId) && item.CourseClass != null)
            .Select(item => item.CourseClass!.MaxTeamSize).ToListAsync(cancellationToken);
        var courseClassMax = classMaxSizes.Count > 0 ? classMaxSizes.Min() : 3;
        var maxMembers = Math.Min(team.Topic?.MaxMembersPerTeam ?? courseClassMax, courseClassMax);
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
        if (!team.Semester.AllowsGroups())
        {
            TempData["Error"] = "Học phần này không tổ chức nhóm.";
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
            .Where(item => item.Kind == SemesterKind.Capstone && item.IsActive
                && (item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"))
                && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)))
            .OrderByDescending(item => item.AcademicYear)
            .ThenByDescending(item => item.Name)
            .ThenBy(item => item.CourseName)
            .ThenBy(item => item.CohortName)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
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
            || (!semester.AllowsGroups() && !string.IsNullOrWhiteSpace(semester.Major) && student.Major != semester.Major))
            return false;

        return await db.SemesterStudentRecords.AnyAsync(item => item.SemesterId == semester.Id && item.StudentId == student.Id, ct);
    }

    private Task<Guid?> AssignedLecturerIdAsync(Guid semesterId, Guid studentId, CancellationToken ct) =>
        db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId && item.StudentId == studentId)
            .Select(item => item.LecturerId ?? item.CourseClass!.LecturerId ?? item.Semester.LecturerId)
            .FirstOrDefaultAsync(ct);

    [HttpGet]
    public async Task<IActionResult> Topics(Guid? semesterId, Guid? courseClassId, CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "team-topics";
        ViewData["Title"] = "Đề tài nhóm thực hiện";
        ViewData["Section"] = "Đồ án học phần";

        var lecturerId = User.GetUserId();
        var teamsQuery = db.Teams.AsNoTracking()
            .Include(t => t.Topic)
            .Include(t => t.Semester)
            .Include(t => t.Leader)
            .Include(t => t.Members).ThenInclude(m => m.Student).ThenInclude(s => s.StudentProfile)
            .Where(t => t.TopicId != null)
            .Where(t => t.Semester.LecturerId == lecturerId
                || (t.Topic != null && t.Topic.LecturerId == lecturerId)
                || t.Members.Any(m => db.SemesterStudentRecords.Any(r => r.SemesterId == t.SemesterId && r.StudentId == m.StudentId && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId)))));

        if (semesterId.HasValue)
            teamsQuery = teamsQuery.Where(t => t.SemesterId == semesterId.Value);

        if (courseClassId.HasValue)
            teamsQuery = teamsQuery.Where(t => t.Members.Any(m => db.SemesterStudentRecords.Any(r => r.SemesterId == t.SemesterId && r.StudentId == m.StudentId && r.CourseClassId == courseClassId.Value)));

        var teams = await teamsQuery
            .OrderBy(t => t.Semester.Name)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        var semesters = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone
                && !item.CourseName.Contains("chuyên ngành")
                && !item.CourseName.Contains("tốt nghiệp")
                && !item.CourseName.Contains("thực tập")
                && (item.LecturerId == lecturerId
                    || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                    || item.CourseClasses.Any(cc => cc.LecturerId == lecturerId)))
            .OrderByDescending(item => item.AcademicYear)
            .ThenByDescending(item => item.Name)
            .Select(item => new { item.Id, Label = (string.IsNullOrWhiteSpace(item.Major) ? "Chung" : item.Major) + " · " + item.CohortName + " · " + item.CourseName + " · " + item.Name })
            .ToListAsync(cancellationToken);

        ViewBag.Semesters = new SelectList(semesters, "Id", "Label", semesterId);
        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.SelectedCourseClassId = courseClassId;

        return View(teams);
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "teams";
        ViewData["Title"] = title;
        ViewData["Section"] = "Đồ án học phần";
    }
}
