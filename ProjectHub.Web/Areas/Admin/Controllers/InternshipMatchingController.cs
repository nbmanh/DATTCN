using System.Text.Json;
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
public sealed class InternshipMatchingController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly InternshipMatchingService matcher;
    private readonly UserManager<AppUser> users;

    public InternshipMatchingController(AppDbContext db, InternshipMatchingService matcher, UserManager<AppUser> users) : base(users)
    {
        this.db = db;
        this.matcher = matcher;
        this.users = users;
    }

    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        var semesters = await ApplyDepartmentScope(db.Semesters.AsNoTracking().Where(x => x.Kind == SemesterKind.Internship), department)
            .OrderByDescending(x => x.RegistrationClosesAt).ToListAsync(ct);
        var selected = semesterId ?? semesters.FirstOrDefault(x => x.IsActive)?.Id;
        ViewBag.Semesters = new SelectList(semesters.Select(x => new { x.Id, Label = $"{x.CohortName} · {x.CourseName} · {x.Name}" }), "Id", "Label", selected);
        ViewBag.SelectedSemesterId = selected;
        ViewData["Title"] = "Phân bổ thực tập"; ViewData["Section"] = "Phân bổ thực tập"; ViewData["Nav"] = "internship-matching";
        if (selected is null) return View(Array.Empty<InternshipMatchingRunViewModel>());

        var runs = await db.InternshipMatchingRuns.Include(x => x.Assignments)
            .Where(x => x.SemesterId == selected).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var userIds = runs.SelectMany(x => x.Assignments).Select(x => x.StudentId).Distinct().ToList();
        var opportunityIds = runs.SelectMany(x => x.Assignments).Select(x => x.OpportunityId).Distinct().ToList();
        var names = await db.Users.Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new { x.FullName, StudentCode = x.StudentProfile == null ? null : x.StudentProfile.StudentCode }, ct);
        var opportunities = await db.InternshipOpportunities.AsNoTracking().Include(x => x.Company)
            .Where(x => x.SemesterId == selected && x.IsApproved)
            .OrderBy(x => x.Title)
            .Select(x => new { x.Id, x.Title, Company = x.Company.Name, x.IsOpen })
            .ToListAsync(ct);
        var opportunityNames = opportunities.ToDictionary(x => x.Id, x => $"{x.Title} · {x.Company}");
        var available = opportunities.Where(x => x.IsOpen).Select(x => new { x.Id, Label = $"{x.Title} · {x.Company}" }).ToList();
        var semester = semesters.FirstOrDefault(x => x.Id == selected);
        if (semester is null) return View(Array.Empty<InternshipMatchingRunViewModel>());
        var eligibleStudents = await EligibleStudentsAsync(semester);
        return View(runs.Select(run => new InternshipMatchingRunViewModel(
            run.Id, semester.Name, run.Strategy.ToString(), run.Summary, run.CreatedAt, run.IsPublished, ReadCriteria(run.ParametersJson),
            run.Assignments.Select(a => new InternshipMatchingAssignmentViewModel(
                a.Id, a.OpportunityId, names.GetValueOrDefault(a.StudentId)?.FullName ?? "?",
                names.GetValueOrDefault(a.StudentId)?.StudentCode ?? "",
                opportunityNames.GetValueOrDefault(a.OpportunityId) ?? "?",
                opportunities.FirstOrDefault(x => x.Id == a.OpportunityId)?.Company ?? "",
                a.PreferenceRank, a.IsLocked,
                available.Select(t => new SelectListItem(t.Label, t.Id.ToString(), t.Id == a.OpportunityId)).ToList())).ToList(),
            eligibleStudents.Where(student => run.Assignments.All(a => a.StudentId != student.Id))
                .Select(student => new UnassignedInternshipStudentViewModel(
                    student.Id, student.FullName, student.StudentCode ?? student.UserName ?? "",
                    available.Select(t => new SelectListItem(t.Label, t.Id.ToString())).ToList())).ToList())).ToList());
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
            db.AddAuditLog(this, "Chạy thử ghép thực tập", "InternshipMatchingRun", run.Id.ToString(),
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
        ViewData["Nav"] = "internship-matching";
        ViewData["Title"] = "Rà soát ghép thực tập";
        ViewData["Section"] = "Rà soát ghép thực tập";
        var run = await db.InternshipMatchingRuns.AsNoTracking().Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == id, ct);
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
        var opportunityIds = run.Assignments.Select(x => x.OpportunityId).Distinct().ToList();
        var students = await db.Users.AsNoTracking().Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new { x.FullName, StudentCode = x.StudentProfile == null ? null : x.StudentProfile.StudentCode }, ct);
        var opportunities = await db.InternshipOpportunities.AsNoTracking().Include(x => x.Company)
            .Where(x => opportunityIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => new { x.Title, Company = x.Company.Name }, ct);
        var eligibleStudents = await EligibleStudentsAsync(semester);
        var assignedStudentIds = run.Assignments.Select(x => x.StudentId).ToHashSet();
        return View(new InternshipMatchingPublicationReviewViewModel(
            run.Id, run.SemesterId, semester.Name, StrategyLabel(run.Strategy), run.Summary, run.CreatedAt,
            run.Assignments.Count(x => x.IsLocked),
            eligibleStudents.Count(x => !assignedStudentIds.Contains(x.Id)),
            run.Assignments.Select(x => new InternshipMatchingPublicationAssignmentViewModel(
                students.GetValueOrDefault(x.StudentId)?.StudentCode ?? "",
                students.GetValueOrDefault(x.StudentId)?.FullName ?? "Chưa rõ sinh viên",
                opportunities.GetValueOrDefault(x.OpportunityId)?.Title ?? "Vị trí đã bị xóa",
                opportunities.GetValueOrDefault(x.OpportunityId)?.Company ?? "",
                x.PreferenceRank, x.IsLocked)).OrderBy(x => x.StudentName).ToList()));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(Guid id, bool confirmed, CancellationToken ct)
    {
        var run = await db.InternshipMatchingRuns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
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
        if (!await db.InternshipMatchingAssignments.AnyAsync(x => x.MatchingRunId == id, ct))
        {
            TempData["Error"] = "Lần chạy này chưa có phân công nào để công bố.";
            return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
        }
        try
        {
            await matcher.PublishAsync(id, ct);
            db.AddAuditLog(this, "Công bố kết quả ghép thực tập", "InternshipMatchingRun", id.ToString(), $"Đợt={run.SemesterId}");
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Đã công bố kết quả ghép và tạo hồ sơ thực tập chờ khoa duyệt.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(ReviewPublication), new { id }); }
        return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAssignment(Guid id, Guid opportunityId, CancellationToken ct)
    {
        var assignment = await db.InternshipMatchingAssignments.Include(x => x.MatchingRun)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (assignment is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, assignment.MatchingRun.SemesterId, ct)) return NotFound();
        if (assignment.MatchingRun.IsPublished) { TempData["Error"] = "Kết quả đã công bố, không thể sửa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        if (!await db.Semesters.AnyAsync(x => x.Id == assignment.MatchingRun.SemesterId && x.IsActive && !x.IsArchived, ct))
        { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ, không thể sửa bản ghép."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        if (assignment.IsLocked) { TempData["Error"] = "Cặp đã khóa; hãy mở khóa trước khi chỉnh sửa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        var opportunity = await db.InternshipOpportunities.FirstOrDefaultAsync(x => x.Id == opportunityId && x.SemesterId == assignment.MatchingRun.SemesterId && x.IsApproved && x.IsOpen, ct);
        if (opportunity is null) { TempData["Error"] = "Vị trí không mở hoặc không thuộc đợt này."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        var occupied = await OccupiedSeatsAsync(assignment.MatchingRun.SemesterId, opportunityId, assignment.MatchingRunId, ct);
        var currentOnThis = await db.InternshipMatchingAssignments.CountAsync(x => x.MatchingRunId == assignment.MatchingRunId && x.OpportunityId == opportunityId && x.Id != assignment.Id, ct);
        if (occupied + currentOnThis + 1 > opportunity.Capacity)
        {
            TempData["Error"] = "Vị trí không còn chỉ tiêu.";
            return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId });
        }
        assignment.OpportunityId = opportunityId;
        assignment.PreferenceRank = await db.InternshipApplications
            .Where(x => x.StudentId == assignment.StudentId && x.OpportunityId == opportunityId)
            .Select(x => (int?)x.PreferenceRank).FirstOrDefaultAsync(ct);
        db.AddAuditLog(this, "Sửa phân công ghép thực tập", "InternshipMatchingRun", assignment.MatchingRunId.ToString(),
            $"Sinh viên={assignment.StudentId}; vị trí={opportunityId}");
        await db.SaveChangesAsync(ct);
        await matcher.RefreshSummaryAsync(assignment.MatchingRunId, ct);
        TempData["Status"] = "Đã chuyển vị trí ghép.";
        return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(Guid id, bool locked, CancellationToken ct)
    {
        var assignment = await db.InternshipMatchingAssignments.Include(x => x.MatchingRun).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (assignment is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, assignment.MatchingRun.SemesterId, ct)) return NotFound();
        if (assignment.MatchingRun.IsPublished) { TempData["Error"] = "Kết quả đã công bố nên không thể đổi trạng thái khóa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        if (!await db.Semesters.AnyAsync(x => x.Id == assignment.MatchingRun.SemesterId && x.IsActive && !x.IsArchived, ct))
        { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ, không thể thay đổi cặp đã khóa."; return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId }); }
        assignment.IsLocked = locked;
        db.AddAuditLog(this, locked ? "Khóa cặp ghép thực tập" : "Mở khóa cặp ghép thực tập", "InternshipMatchingRun", assignment.MatchingRunId.ToString(),
            $"Sinh viên={assignment.StudentId}; vị trí={assignment.OpportunityId}");
        await db.SaveChangesAsync(ct);
        await matcher.RefreshSummaryAsync(assignment.MatchingRunId, ct);
        TempData["Status"] = locked ? "Đã khóa phân công; có thể chạy lại phần còn lại từ bản thử." : "Đã mở khóa phân công.";
        return RedirectToAction(nameof(Index), new { semesterId = assignment.MatchingRun.SemesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAssignment(Guid runId, Guid studentId, Guid opportunityId, CancellationToken ct)
    {
        var run = await db.InternshipMatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == runId, ct);
        if (run is null) return NotFound();
        if (!await CanAccessSemesterAsync(db, run.SemesterId, ct)) return NotFound();
        if (run.IsPublished) { TempData["Error"] = "Kết quả đã công bố."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        if (!await db.Semesters.AnyAsync(x => x.Id == run.SemesterId && x.IsActive && !x.IsArchived, ct))
        { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ, không thể sửa bản ghép."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        if (run.Assignments.Any(x => x.StudentId == studentId)) { TempData["Error"] = "Sinh viên đã có phân công trong lần chạy này."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        var semester = await db.Semesters.FirstAsync(x => x.Id == run.SemesterId, ct);
        var student = (await EligibleStudentsAsync(semester)).FirstOrDefault(x => x.Id == studentId);
        var opportunity = await db.InternshipOpportunities.FirstOrDefaultAsync(x => x.Id == opportunityId && x.SemesterId == run.SemesterId && x.IsApproved && x.IsOpen, ct);
        if (student is null || opportunity is null) { TempData["Error"] = "Sinh viên chưa đủ điều kiện hoặc vị trí không mở trong đợt này."; return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId }); }
        var occupied = await OccupiedSeatsAsync(run.SemesterId, opportunityId, run.Id, ct);
        var preview = run.Assignments.Count(x => x.OpportunityId == opportunityId);
        if (occupied + preview + 1 > opportunity.Capacity)
        {
            TempData["Error"] = "Vị trí không còn đủ chỉ tiêu.";
            return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
        }
        var preferenceRank = await db.InternshipApplications
            .Where(x => x.StudentId == studentId && x.OpportunityId == opportunityId)
            .Select(x => (int?)x.PreferenceRank).FirstOrDefaultAsync(ct);
        run.Assignments.Add(new InternshipMatchingAssignment
        {
            Id = Guid.NewGuid(), MatchingRunId = run.Id, StudentId = studentId, OpportunityId = opportunityId,
            PreferenceRank = preferenceRank, IsLocked = true
        });
        db.AddAuditLog(this, "Ghép thủ công sinh viên và vị trí thực tập", "InternshipMatchingRun", runId.ToString(),
            $"Sinh viên={studentId}; vị trí={opportunityId}");
        await db.SaveChangesAsync(ct);
        await matcher.RefreshSummaryAsync(runId, ct);
        TempData["Status"] = $"Đã ghép thủ công {student.FullName} với {opportunity.Title} và khóa cặp.";
        return RedirectToAction(nameof(Index), new { semesterId = run.SemesterId });
    }

    private async Task<int> OccupiedSeatsAsync(Guid semesterId, Guid opportunityId, Guid runId, CancellationToken ct) =>
        await db.InternshipPlacements.CountAsync(x => x.SemesterId == semesterId && x.OpportunityId == opportunityId
            && x.Status != InternshipPlacementStatus.Rejected
            && !db.InternshipMatchingAssignments.Any(a => a.MatchingRunId == runId && a.StudentId == x.StudentId), ct);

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

    private static string StrategyLabel(MatchingStrategy strategy) => strategy switch
    {
        MatchingStrategy.GaleShapleyStudentProposing => "Theo nguyện vọng sinh viên",
        MatchingStrategy.GaleShapleyTopicProposing => "Theo ưu tiên doanh nghiệp, sinh viên chọn đề nghị phù hợp nhất",
        MatchingStrategy.SerialDictatorshipByGpa => "Ưu tiên theo GPA",
        MatchingStrategy.HungarianMaximumPreference => "Tối đa nguyện vọng được đáp ứng",
        _ => "Phương án phân vị trí thực tập"
    };
}
