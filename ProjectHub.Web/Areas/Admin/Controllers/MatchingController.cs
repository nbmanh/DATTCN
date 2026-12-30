using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class MatchingController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly TopicMatchingService matcher;
    private readonly UserManager<AppUser> users;

    public MatchingController(AppDbContext db, TopicMatchingService matcher, UserManager<AppUser> users) : base(users)
    {
        this.db = db;
        this.matcher = matcher;
        this.users = users;
    }

    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        var semesters = await ApplyDepartmentScope(db.Semesters.AsNoTracking().Where(x => x.Kind == SemesterKind.Capstone), department).OrderByDescending(x => x.RegistrationClosesAt).ToListAsync(ct);
        var selected = semesterId ?? semesters.FirstOrDefault(x => x.IsActive)?.Id;
        ViewBag.Semesters = new SelectList(semesters.Select(x => new { x.Id, Label = $"{x.CohortName} · {x.CourseName} · {x.Name}" }), "Id", "Label", selected);
        ViewBag.SelectedSemesterId = selected;
        ViewData["Title"] = "Ghép nguyện vọng"; ViewData["Section"] = "Ghép nguyện vọng";
        if (selected is null) return View(Array.Empty<MatchingRunViewModel>());
        var runs = await db.MatchingRuns.Include(x => x.Assignments).Where(x => x.SemesterId == selected).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var userIds = runs.SelectMany(x => x.Assignments).Select(x => x.StudentId).Distinct().ToList();
        var topicIds = runs.SelectMany(x => x.Assignments).Select(x => x.TopicId).Distinct().ToList();
            var names = await db.Users.Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => new { x.FullName, StudentCode = x.StudentProfile == null ? null : x.StudentProfile.StudentCode }, ct);
        var topicNames = await db.Topics.Where(x => topicIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Title, ct);
        var availableTopics = await db.Topics.AsNoTracking().Where(x => x.SemesterId == selected && x.Status == TopicStatus.Open).OrderBy(x => x.Title).Select(x => new { x.Id, x.Title }).ToListAsync(ct);
        var semester = semesters.First(x => x.Id == selected);
        var eligibleStudents = await EligibleStudentsAsync(semester);
        return View(runs.Select(run => new MatchingRunViewModel(run.Id, semesters.First(x => x.Id == run.SemesterId).Name, run.Strategy.ToString(), run.Summary, run.CreatedAt, run.IsPublished, ReadCriteria(run.ParametersJson),
            run.Assignments.Select(a => new MatchingAssignmentViewModel(a.Id, a.TopicId, names.GetValueOrDefault(a.StudentId)?.FullName ?? "?", names.GetValueOrDefault(a.StudentId)?.StudentCode ?? "", topicNames.GetValueOrDefault(a.TopicId) ?? "?", a.PreferenceRank, a.IsLocked, availableTopics.Select(t => new SelectListItem(t.Title, t.Id.ToString(), t.Id == a.TopicId)).ToList())).ToList(),
            eligibleStudents.Where(student => run.Assignments.All(a => a.StudentId != student.Id)).Select(student => new UnassignedMatchingStudentViewModel(student.Id, student.FullName, student.StudentCode ?? student.UserName ?? "", availableTopics.Select(t => new SelectListItem(t.Title, t.Id.ToString())).ToList())).ToList())).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Run(RunMatchingInput input, CancellationToken ct)
    {
        if (!await CanAccessSemesterAsync(db, input.SemesterId, ct)) return NotFound();
        if (!ModelState.IsValid || !Enum.IsDefined(input.Strategy) || input.Criteria is null || input.Criteria.TotalWeight != 100)
        {
            TempData["Error"] = "Kiểm tra thuật toán và bảo đảm tổng tỷ trọng tiêu chí bằng 100%.";
            return RedirectToAction(nameof(Index), new { semesterId = input.SemesterId });
        }
        try
        {
            var run = await matcher.PreviewAsync(input.SemesterId, input.Strategy, User.GetUserId(), input.BaseRunId, input.Criteria, ct);
            db.AddAuditLog(this, "Chạy thử ghép đề tài", "MatchingRun", run.Id.ToString(),
                $"Đợt={input.SemesterId}; thuật toán={input.Strategy}; kết quả={run.Summary}");
            await db.SaveChangesAsync(ct);
            TempData["Status"] = $"Bản chạy thử đã lưu: {run.Summary}";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { semesterId = input.SemesterId });
    }

    [HttpGet]
    public async Task<IActionResult> ReviewPublication(Guid id, CancellationToken ct)
    {
        ViewData["Nav"] = "matching";
        ViewData["Title"] = "Rà soát kết quả ghép";
        ViewData["Section"] = "Rà soát kết quả ghép";
        var run = await db.MatchingRuns.AsNoTracking().Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (run is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, run.SemesterId, ct)) return NotFound();
        if (run.IsPublished)
        {
            TempData["Status"] = "Kết quả lần ghép này đã được công bố.";
            return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
        }

        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == run.SemesterId, ct);
        if (semester is null) return NotFound();
        var userIds = run.Assignments.Select(x => x.StudentId).Distinct().ToList();
        var topicIds = run.Assignments.Select(x => x.TopicId).Distinct().ToList();
        var students = await db.Users.AsNoTracking().Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new { x.FullName, StudentCode = x.StudentProfile == null ? null : x.StudentProfile.StudentCode }, ct);
        var topics = await db.Topics.AsNoTracking().Where(x => topicIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Title, ct);
        var eligibleStudents = await EligibleStudentsAsync(semester);
        var assignedStudentIds = run.Assignments.Select(x => x.StudentId).ToHashSet();
        var review = new MatchingPublicationReviewViewModel(
            run.Id,
            run.SemesterId,
            semester.Name,
            run.Strategy.ToString() switch
            {
                "GaleShapleyStudentProposing" => "Theo nguyện vọng sinh viên",
                "GaleShapleyTopicProposing" => "Theo ưu tiên đề tài, sinh viên chọn đề nghị phù hợp nhất",
                "SerialDictatorshipByGpa" => "Ưu tiên theo GPA",
                "HungarianMaximumPreference" => "Tối đa nguyện vọng được đáp ứng",
                _ => "Phương án phân đề tài"
            },
            run.Summary,
            run.CreatedAt,
            run.Assignments.Count(x => x.IsLocked),
            eligibleStudents.Count(x => !assignedStudentIds.Contains(x.Id)),
            run.Assignments.Select(x => new MatchingPublicationAssignmentViewModel(
                students.GetValueOrDefault(x.StudentId)?.StudentCode ?? "",
                students.GetValueOrDefault(x.StudentId)?.FullName ?? "Chưa rõ sinh viên",
                topics.GetValueOrDefault(x.TopicId) ?? "Đề tài đã bị xóa",
                x.PreferenceRank,
                x.IsLocked)).OrderBy(x => x.StudentName).ToList());
        return View(review);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(Guid id, bool confirmed, string? partialPublishReason, CancellationToken ct)
    {
        var run = await db.MatchingRuns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (run is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, run.SemesterId, ct)) return NotFound();
        if (run.IsPublished)
        {
            TempData["Status"] = "Kết quả lần ghép này đã được công bố.";
            return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
        }
        if (!confirmed)
        {
            TempData["Error"] = "Hãy xác nhận đã kiểm tra danh sách phân công trước khi công bố.";
            return RedirectToAction(nameof(ReviewPublication), new { id });
        }
        if (!await db.MatchingAssignments.AnyAsync(x => x.MatchingRunId == id, ct))
        {
            TempData["Error"] = "Lần chạy này chưa có phân công nào để công bố.";
            return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
        }

        var assignedStudentIds = await db.MatchingAssignments.AsNoTracking()
            .Where(x => x.MatchingRunId == id)
            .Select(x => x.StudentId)
            .ToListAsync(ct);
        var unassignedCount = await db.SemesterStudentRecords.AsNoTracking()
            .CountAsync(r => r.SemesterId == run.SemesterId && !assignedStudentIds.Contains(r.StudentId), ct);

        if (unassignedCount > 0 && string.IsNullOrWhiteSpace(partialPublishReason))
        {
            TempData["Error"] = $"Còn {unassignedCount} sinh viên chưa được ghép. Vui lòng nhập lý do ngoại lệ để công bố một phần.";
            return RedirectToAction(nameof(ReviewPublication), new { id });
        }

        try
        {
            await matcher.PublishAsync(id, ct);
            var auditDetail = unassignedCount > 0
                ? $"Đợt={run.SemesterId}; Chưa ghép={unassignedCount}; Lý do ngoại lệ={partialPublishReason!.Trim()}"
                : $"Đợt={run.SemesterId}";
            db.AddAuditLog(this, "Công bố kết quả ghép đề tài", "MatchingRun", id.ToString(), auditDetail);
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Đã công bố kết quả ghép và tạo/cập nhật nhóm sinh viên.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(ReviewPublication), new { id }); }
        return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAssignment(Guid id, Guid topicId, CancellationToken ct)
    {
        var assignment = await db.MatchingAssignments.Include(x => x.MatchingRun).ThenInclude(x => x.Assignments)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (assignment is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, assignment.MatchingRun.SemesterId, ct)) return NotFound();
        if (assignment.MatchingRun.IsPublished) { TempData["Error"] = "Kết quả đã công bố, không thể sửa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        if (!await db.Semesters.AnyAsync(x => x.Id == assignment.MatchingRun.SemesterId && x.IsActive && !x.IsArchived, ct))
        { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ, không thể sửa bản ghép."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        if (assignment.IsLocked) { TempData["Error"] = "Cặp đã khóa; hãy mở khóa trước khi chỉnh sửa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        var topic = await db.Topics.FirstOrDefaultAsync(x => x.Id == topicId && x.SemesterId == assignment.MatchingRun.SemesterId && x.Status == TopicStatus.Open, ct);
        if (topic is null) { TempData["Error"] = "Đề tài không mở hoặc không thuộc đợt này."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        var semesterId = assignment.MatchingRun.SemesterId;
        var runId = assignment.MatchingRunId;
        var previousTopicId = assignment.TopicId;
        var team = await db.Teams.Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.SemesterId == semesterId && x.TopicId == null
                && x.Members.Any(member => member.StudentId == assignment.StudentId), ct);
        var memberIds = team?.Members.Select(member => member.StudentId).ToHashSet() ?? [assignment.StudentId];
        if (team is not null && memberIds.Count > topic.MaxMembersPerTeam)
        {
            TempData["Error"] = $"Nhóm {team.Name} vượt số thành viên tối đa của đề tài.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var eligibleIds = (await EligibleStudentsAsync(await db.Semesters.FirstAsync(x => x.Id == semesterId, ct)))
            .Select(student => student.Id).ToHashSet();
        if (memberIds.Any(memberId => !eligibleIds.Contains(memberId)))
        {
            TempData["Error"] = "Không thể chuyển đề tài vì có thành viên chưa đủ điều kiện trong đợt này.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var groupAssignments = assignment.MatchingRun.Assignments.Where(item => memberIds.Contains(item.StudentId)).ToList();
        if (groupAssignments.Any(item => item.IsLocked && item.TopicId != topicId))
        {
            TempData["Error"] = "Một thành viên trong nhóm đã khóa ở đề tài khác. Mở khóa cả nhóm trước khi đổi.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        var groupLocked = groupAssignments.Any(item => item.IsLocked);

        var existingTeams = await db.Teams.CountAsync(item => item.SemesterId == semesterId && item.TopicId == topicId, ct);
        var fixedStudentIds = await db.TeamMembers.Where(item => item.SemesterId == semesterId && item.Team.TopicId == topicId)
            .Select(item => item.StudentId).ToListAsync(ct);
        var freeSeats = Math.Max(0, (topic.MaxTeams - existingTeams) * topic.MaxMembersPerTeam);
        var assignedOutside = assignment.MatchingRun.Assignments.Count(item => item.TopicId == topicId
            && !memberIds.Contains(item.StudentId) && !fixedStudentIds.Contains(item.StudentId));
        var groupSeats = memberIds.Count(memberId => !fixedStudentIds.Contains(memberId));
        if (assignedOutside + groupSeats > freeSeats)
        {
            TempData["Error"] = "Đề tài đã đủ sức chứa trong lần ghép này.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        foreach (var memberId in memberIds)
        {
            var memberAssignment = groupAssignments.FirstOrDefault(item => item.StudentId == memberId);
            var rank = await db.TopicPreferences.Where(item => item.SemesterId == semesterId
                && item.StudentId == memberId && item.TopicId == topicId)
                .Select(item => (int?)item.Rank).FirstOrDefaultAsync(ct);
            if (memberAssignment is null)
            {
                assignment.MatchingRun.Assignments.Add(new MatchingAssignment
                {
                    Id = Guid.NewGuid(), MatchingRunId = runId, StudentId = memberId,
                    TopicId = topicId, PreferenceRank = rank, IsLocked = groupLocked
                });
            }
            else
            {
                memberAssignment.TopicId = topicId;
                memberAssignment.PreferenceRank = rank;
                memberAssignment.IsLocked = groupLocked;
            }
        }
        db.AddAuditLog(this, "Sửa phân công ghép đề tài", "MatchingRun", runId.ToString(),
            $"Nhóm={team?.Name ?? "sinh viên"}; đề tài cũ={previousTopicId}; đề tài mới={topic.Id}");
        await db.SaveChangesAsync(ct);
        await matcher.RefreshSummaryAsync(runId, ct);
        TempData["Status"] = team is null ? "Đã cập nhật phân công cho bản chạy thử."
            : $"Đã chuyển cả nhóm {team.Name} sang đề tài đã chọn.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(Guid id, bool locked, CancellationToken ct)
    {
        var assignment = await db.MatchingAssignments.Include(x => x.MatchingRun).ThenInclude(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (assignment is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, assignment.MatchingRun.SemesterId, ct)) return NotFound();
        if (assignment.MatchingRun.IsPublished) { TempData["Error"] = "Kết quả đã công bố nên không thể đổi trạng thái khóa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        if (!await db.Semesters.AnyAsync(x => x.Id == assignment.MatchingRun.SemesterId && x.IsActive && !x.IsArchived, ct))
        { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ, không thể thay đổi cặp đã khóa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        var team = await db.Teams.Include(x => x.Members)
            .FirstOrDefaultAsync(x => x.SemesterId == assignment.MatchingRun.SemesterId && x.TopicId == null
                && x.Members.Any(member => member.StudentId == assignment.StudentId), ct);
        var memberIds = team?.Members.Select(member => member.StudentId).ToHashSet() ?? [assignment.StudentId];
        var groupAssignments = assignment.MatchingRun.Assignments.Where(x => memberIds.Contains(x.StudentId)).ToList();
        if (groupAssignments.Count != memberIds.Count)
        {
            TempData["Error"] = $"Chưa thể khóa nhóm {team?.Name ?? "này"}: cần ghép đủ tất cả thành viên trước.";
            return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId });
        }
        foreach (var groupAssignment in groupAssignments) groupAssignment.IsLocked = locked;
        db.AddAuditLog(this, locked ? "Khóa cặp ghép đề tài" : "Mở khóa cặp ghép đề tài", "MatchingRun", assignment.MatchingRunId.ToString(),
            $"Nhóm={team?.Name ?? "sinh viên"}; thành viên={memberIds.Count}; đề tài={assignment.TopicId}");
        await db.SaveChangesAsync(ct);
        await matcher.RefreshSummaryAsync(assignment.MatchingRunId, ct);
        TempData["Status"] = locked ? $"Đã khóa phân công{(team is null ? "" : $" cho nhóm {team.Name}")}; có thể chạy lại phần còn lại từ bản thử."
            : $"Đã mở khóa phân công{(team is null ? "" : $" cho nhóm {team.Name}")}.";
        return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAssignment(Guid runId, Guid studentId, Guid topicId, CancellationToken ct)
    {
        var run = await db.MatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == runId, ct);
        if (run is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, run.SemesterId, ct)) return NotFound();
        if (run.IsPublished) { TempData["Error"] = "Kết quả đã công bố."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        if (!await db.Semesters.AnyAsync(x => x.Id == run.SemesterId && x.IsActive && !x.IsArchived, ct))
        { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ, không thể sửa bản ghép."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        if (run.Assignments.Any(x => x.StudentId == studentId)) { TempData["Error"] = "Sinh viên đã có phân công trong lần chạy này."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        var semester = await db.Semesters.FirstAsync(x => x.Id == run.SemesterId, ct);
        var eligible = await EligibleStudentsAsync(semester);
        var student = eligible.FirstOrDefault(x => x.Id == studentId);
        var topic = await db.Topics.FirstOrDefaultAsync(x => x.Id == topicId && x.SemesterId == run.SemesterId && x.Status == TopicStatus.Open, ct);
        if (student is null || topic is null) { TempData["Error"] = "Sinh viên chưa đủ điều kiện hoặc đề tài không mở trong đợt này."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }

        var group = await db.Teams.Include(x => x.Members).Where(x => x.SemesterId == run.SemesterId && x.TopicId == null && x.Members.Any(m => m.StudentId == studentId)).FirstOrDefaultAsync(ct);
        var memberIds = group?.Members.Select(x => x.StudentId).ToList() ?? [studentId];
        if (memberIds.Any(memberId => !eligible.Any(x => x.Id == memberId)) || memberIds.Any(memberId => run.Assignments.Any(x => x.StudentId == memberId)))
        { TempData["Error"] = "Không thể ghép thủ công vì một thành viên trong nhóm không đủ điều kiện hoặc đã có phân công."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        if (memberIds.Count > topic.MaxMembersPerTeam) { TempData["Error"] = "Số thành viên nhóm vượt sức chứa tối đa của đề tài."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }

        var existingTeams = await db.Teams.CountAsync(x => x.TopicId == topicId, ct);
        var availableStudents = Math.Max(0, (topic.MaxTeams - existingTeams) * topic.MaxMembersPerTeam);
        var alreadyMatched = run.Assignments.Where(x => x.TopicId == topicId).ToList();
        var fixedStudentIds = await db.TeamMembers.Where(x => x.Team.TopicId == topicId).Select(x => x.StudentId).ToListAsync(ct);
        var previewStudents = alreadyMatched.Count(x => !fixedStudentIds.Contains(x.StudentId));
        var addedMembers = memberIds.Count(x => !fixedStudentIds.Contains(x));
        if (previewStudents + addedMembers > availableStudents) { TempData["Error"] = "Đề tài không còn đủ sức chứa cho phân công này."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }

        foreach (var memberId in memberIds)
        {
            var preferenceRank = await db.TopicPreferences.Where(x => x.SemesterId == run.SemesterId && x.StudentId == memberId && x.TopicId == topicId).Select(x => (int?)x.Rank).FirstOrDefaultAsync(ct);
            run.Assignments.Add(new MatchingAssignment { Id = Guid.NewGuid(), MatchingRunId = run.Id, StudentId = memberId, TopicId = topicId, PreferenceRank = preferenceRank, IsLocked = true });
        }
        db.AddAuditLog(this, "Ghép thủ công sinh viên và đề tài", "MatchingRun", runId.ToString(),
            $"Sinh viên={string.Join(",", memberIds)}; đề tài={topic.Id}; nhóm={group?.Name ?? "cá nhân"}");
        await db.SaveChangesAsync(ct);
        await matcher.RefreshSummaryAsync(runId, ct);
        TempData["Status"] = $"Đã ghép thủ công {group?.Name ?? student.FullName} với {topic.Title} và khóa cặp.";
        return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
    }

    private async Task<List<AppUser>> EligibleStudentsAsync(Semester semester)
    {
        var students = (await users.GetUsersInRoleAsync("Student")).Where(x => x.IsActive &&
            (!semester.MinimumGpa.HasValue || x.GPA >= semester.MinimumGpa) && (!semester.MinimumCredits.HasValue || x.CompletedCredits >= semester.MinimumCredits) &&
            (string.IsNullOrWhiteSpace(semester.Department) || x.Department == semester.Department) && (string.IsNullOrWhiteSpace(semester.Major) || x.Major == semester.Major)).ToList();
        var roster = await db.SemesterStudentRecords.Where(x => x.SemesterId == semester.Id).Select(x => x.StudentId).ToListAsync();
        if (semester.AcademicCohortId is Guid cohortId)
        {
            var classIds = await db.AcademicCatalogEntries.AsNoTracking()
                .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive && item.ParentId == cohortId)
                .Select(item => item.Id).ToListAsync();
            roster = await db.StudentProfiles.AsNoTracking().Where(profile => roster.Contains(profile.UserId)
                    && profile.AcademicClassId.HasValue && classIds.Contains(profile.AcademicClassId.Value))
                .Select(profile => profile.UserId).ToListAsync();
        }
        return students.Where(x => roster.Contains(x.Id)).OrderBy(x => x.FullName).ToList();
    }

    private static MatchingCriteria ReadCriteria(string json)
    {
        try { return JsonSerializer.Deserialize<MatchingCriteria>(json) ?? new MatchingCriteria(); }
        catch (JsonException) { return new MatchingCriteria(); }
    }
}
