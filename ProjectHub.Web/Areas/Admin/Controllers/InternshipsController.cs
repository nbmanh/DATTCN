using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class InternshipsController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly UserManager<AppUser> users;
    private readonly InternshipFinalGradeService finalGrades;

    public InternshipsController(AppDbContext db, UserManager<AppUser> users, InternshipFinalGradeService finalGrades) : base(users)
    {
        this.db = db;
        this.users = users;
        this.finalGrades = finalGrades;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        ViewData["Title"] = "Phân công thực tập"; ViewData["Section"] = "Phân công thực tập";
        var lecturers = (await users.GetUsersInRoleAsync("Lecturer")).Where(x => x.IsActive).OrderBy(x => x.FullName).Select(x => new { x.Id, x.FullName }).ToList();
        ViewBag.Lecturers = new SelectList(lecturers, "Id", "FullName");
        var pending = await db.InternshipPlacements.Include(x => x.Company).Include(x => x.Opportunity).Include(x => x.Semester).Include(x => x.FacultyAdvisor).Include(x => x.CompanyMentor).Include(x => x.Student)
            .Include(x => x.Events).ThenInclude(x => x.Actor)
            .Where(x => (x.Status == InternshipPlacementStatus.Pending || x.Status == InternshipPlacementStatus.NeedsSupplement
                || (x.Status == InternshipPlacementStatus.Approved && x.FacultyAdvisorId == null))
                && (department == null || x.Semester.Department == department))
            .OrderBy(x => x.Status).ThenBy(x => x.Semester.Name).ToListAsync(ct);
        ViewBag.Evaluations = await db.InternshipEvaluations.Include(x => x.Placement).ThenInclude(x => x.Student)
            .Include(x => x.Placement).ThenInclude(x => x.Semester)
            .Include(x => x.Grades).ThenInclude(x => x.Criterion)
            .Where(x => !x.IsPublished && x.Kind != InternshipEvaluatorKind.StudentCompanyReview
                && (department == null || x.Placement.Semester.Department == department))
            .ToListAsync(ct);
        return View(pending);
    }

    [HttpGet]
    public async Task<IActionResult> Grades(Guid? semesterId, Guid? courseClassId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        var semesters = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Internship && (department == null || item.Department == department))
            .OrderByDescending(item => item.IsActive && !item.IsArchived)
            .ThenByDescending(item => item.AcademicYear)
            .ThenBy(item => item.Name)
            .ToListAsync(ct);
        if (semesters.Count == 0)
        {
            ViewBag.Semesters = new SelectList(Array.Empty<Semester>());
            ViewData["Nav"] = "internships";
            ViewData["Title"] = "Bảng điểm thực tập";
            ViewData["Section"] = "Bảng điểm thực tập";
            return View(new InternshipFinalGradesPage(Guid.Empty, "", null, null, null, []));
        }

        var semester = semesterId.HasValue
            ? semesters.FirstOrDefault(item => item.Id == semesterId.Value)
            : semesters.FirstOrDefault(item => item.IsActive && !item.IsArchived) ?? semesters[0];
        if (semester is null) return NotFound();

        ViewBag.Semesters = new SelectList(semesters, "Id", "Name", semester.Id);
        var classes = await db.CourseClasses.AsNoTracking().Where(item => item.SemesterId == semester.Id)
            .OrderBy(item => item.Code).ThenBy(item => item.Name).ToListAsync(ct);
        var selectedClassId = classes.Any(item => item.Id == courseClassId) ? courseClassId : null;
        ViewBag.CourseClasses = new SelectList(classes, "Id", "Name", selectedClassId);
        ViewData["Nav"] = "internships";
        ViewData["Title"] = "Bảng điểm thực tập";
        ViewData["Section"] = "Bảng điểm thực tập";
        var rows = await finalGrades.GetForSemesterAsync(semester.Id, ct, selectedClassId);
        return View(new InternshipFinalGradesPage(semester.Id, semester.Name,
            semester.InternshipCompanyGradeWeight, semester.InternshipFacultyGradeWeight, selectedClassId, rows));
    }

    [HttpGet]
    public async Task<IActionResult> ExportGrades(Guid semesterId, Guid? courseClassId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        var semester = await db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == semesterId && item.Kind == SemesterKind.Internship
                && (department == null || item.Department == department), ct);
        if (semester is null) return NotFound();
        if (courseClassId.HasValue && !await db.CourseClasses.AnyAsync(item => item.Id == courseClassId && item.SemesterId == semester.Id, ct)) return NotFound();

        var rows = await finalGrades.GetForSemesterAsync(semester.Id, ct, courseClassId);
        var sheetRows = new List<IReadOnlyList<string>>
        {
            new[] { "Lớp học phần", "Mã lớp", "Mã sinh viên", "Họ tên", "Đơn vị thực tập", "Vị trí", "Giảng viên hướng dẫn", "Điểm doanh nghiệp", "Điểm giảng viên", "Tổng kết", "Trạng thái" }
        };
        sheetRows.AddRange(rows.Select(item => (IReadOnlyList<string>)new[]
        {
            item.CourseClassName, item.CourseClassCode, item.StudentCode, item.StudentName, item.CompanyName, item.OpportunityTitle,
            item.FacultyAdvisorName ?? "", item.CompanyScore?.ToString("0.00") ?? "",
            item.FacultyScore?.ToString("0.00") ?? "", item.FinalScore?.ToString("0.00") ?? "", item.Status
        }));
        var bytes = SimpleXlsxExporter.Create(("Bảng điểm thực tập", (IReadOnlyList<IReadOnlyList<string>>)sheetRows));

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Xuất bảng điểm thực tập",
            EntityType = "Đợt thực tập", EntityId = semester.Id.ToString(),
            Details = $"Đợt={semester.Name}; lớp={courseClassId?.ToString() ?? "Tất cả"}; số hồ sơ={rows.Count}; định dạng=Excel",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"projecthub-diem-thuc-tap-{semester.AcademicYear}.xlsx");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, InternshipPlacementStatus status, Guid? facultyAdvisorId, string? reviewNote, CancellationToken ct)
    {
        if (status is not (InternshipPlacementStatus.Approved or InternshipPlacementStatus.NeedsSupplement or InternshipPlacementStatus.Rejected))
            return BadRequest();
        var note = (reviewNote ?? string.Empty).Trim();
        if ((status is InternshipPlacementStatus.NeedsSupplement or InternshipPlacementStatus.Rejected)
            && (note.Length < 5 || note.Length > 1200))
        {
            TempData["Error"] = "Ghi rõ lý do khi yêu cầu bổ sung hoặc từ chối hồ sơ.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var placement = await db.InternshipPlacements.Include(x => x.Company).Include(x => x.Semester).Include(x => x.FacultyAdvisor)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (placement is null || !placement.Semester.IsActive || placement.Semester.IsArchived || !await CanAccessSemesterAsync(db, placement.SemesterId, ct)) return NotFound();

        if (placement.Status == InternshipPlacementStatus.Rejected)
        {
            TempData["Error"] = "Hồ sơ đã bị từ chối. Hãy gửi yêu cầu phát sinh nếu cần xem xét lại.";
            return RedirectToAction(nameof(Index));
        }
        if (placement.Status == InternshipPlacementStatus.Approved && status != InternshipPlacementStatus.Approved)
        {
            TempData["Error"] = "Hồ sơ đã được duyệt. Hãy gửi yêu cầu phát sinh để thay đổi trạng thái đã chốt.";
            return RedirectToAction(nameof(Index));
        }

        if (status == InternshipPlacementStatus.Approved
            && (!placement.StartsAt.HasValue || !placement.EndsAt.HasValue
                || (placement.EndsAt.Value.Date - placement.StartsAt.Value.Date).TotalDays + 1 < placement.Semester.RequiredInternshipWeeks * 7))
        {
            TempData["Error"] = $"Thời gian thực tập phải đủ tối thiểu {placement.Semester.RequiredInternshipWeeks} tuần trước khi duyệt.";
            return RedirectToAction(nameof(Index));
        }

        var nextAdvisorId = facultyAdvisorId ?? placement.FacultyAdvisorId;
        if (status == InternshipPlacementStatus.Approved && nextAdvisorId is null)
        { TempData["Error"] = "Chọn giảng viên hướng dẫn trước khi duyệt nơi thực tập."; return RedirectToAction(nameof(Index)); }
        AppUser? nextAdvisor = null;
        if (nextAdvisorId is Guid lecturerId)
        {
            nextAdvisor = await users.FindByIdAsync(lecturerId.ToString());
            var department = await DepartmentScopeAsync();
            if (nextAdvisor is null || !nextAdvisor.IsActive || !await users.IsInRoleAsync(nextAdvisor, "Lecturer")
                || (department is not null && !string.Equals(nextAdvisor.Department?.Trim(), department, StringComparison.OrdinalIgnoreCase)))
            { TempData["Error"] = "Người hướng dẫn phải là giảng viên đang hoạt động trong phạm vi được quản lý."; return RedirectToAction(nameof(Index)); }

            var currentLoad = await db.InternshipPlacements.CountAsync(x => x.Id != id && x.SemesterId == placement.SemesterId && x.FacultyAdvisorId == lecturerId && x.IsApproved, ct);
            var semesterCapacity = await db.SemesterLecturerCapacities.Where(x => x.SemesterId == placement.SemesterId && x.LecturerId == lecturerId)
                .Select(x => (int?)x.AdvisorCapacity).FirstOrDefaultAsync(ct);
            var effectiveCapacity = semesterCapacity ?? nextAdvisor.SupervisorCapacity;
            if (status == InternshipPlacementStatus.Approved && effectiveCapacity.HasValue && currentLoad >= effectiveCapacity.Value)
            { TempData["Error"] = $"{nextAdvisor.FullName} đã đạt hạn mức {effectiveCapacity} sinh viên hướng dẫn trong đợt này."; return RedirectToAction(nameof(Index)); }
        }
        if (status == InternshipPlacementStatus.Approved && !placement.Company.IsApproved) { TempData["Error"] = "Duyệt doanh nghiệp trước khi duyệt nơi thực tập."; return RedirectToAction(nameof(Index)); }

        var oldStatus = placement.Status;
        var oldAdvisorId = placement.FacultyAdvisorId;
        var advisorChanged = oldAdvisorId != nextAdvisorId;
        if (oldStatus == status && !advisorChanged)
        {
            TempData["Status"] = "Hồ sơ không có thay đổi.";
            return RedirectToAction(nameof(Index));
        }

        var now = DateTimeOffset.UtcNow;
        placement.Status = status;
        placement.IsApproved = status == InternshipPlacementStatus.Approved;
        placement.FacultyAdvisorId = nextAdvisorId;
        if (placement.Company.AccountUserId is Guid mentor) placement.CompanyMentorId = mentor;
        var action = oldStatus != status ? status switch
        {
            InternshipPlacementStatus.Approved => "Duyệt nơi thực tập",
            InternshipPlacementStatus.NeedsSupplement => "Yêu cầu bổ sung hồ sơ",
            _ => "Từ chối nơi thực tập"
        } : "Đổi giảng viên hướng dẫn";
        var noteParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(note)) noteParts.Add(note);
        if (advisorChanged)
            noteParts.Add($"Giảng viên hướng dẫn: {placement.FacultyAdvisor?.FullName ?? "Chưa phân công"} → {nextAdvisor?.FullName ?? "Chưa phân công"}.");
        var eventNote = string.Join(" ", noteParts);
        if (status == InternshipPlacementStatus.Approved)
        {
            var existingWeeks = await db.InternshipLogWeeks.Where(item => item.PlacementId == placement.Id)
                .Select(item => item.WeekNumber).ToListAsync(ct);
            db.InternshipLogWeeks.AddRange(InternshipLogWeekScheduler.CreateMissingWeeks(placement, existingWeeks));
        }
        placement.Events.Add(new InternshipPlacementEvent
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), FromStatus = oldStatus, ToStatus = status,
            Action = action, Note = eventNote, CreatedAt = now
        });

        var notificationTitle = status switch
        {
            InternshipPlacementStatus.Approved => "Nơi thực tập đã được duyệt",
            InternshipPlacementStatus.NeedsSupplement => "Hồ sơ thực tập cần bổ sung",
            _ => "Hồ sơ thực tập chưa được duyệt"
        };
        var notificationBody = string.IsNullOrWhiteSpace(eventNote) ? notificationTitle : eventNote;
        db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = placement.StudentId, SemesterId = placement.SemesterId, Title = notificationTitle, Body = notificationBody, Link = "/Student/Internships", CreatedAt = now });
        if (status == InternshipPlacementStatus.Approved && nextAdvisorId is Guid assignedFaculty && (oldStatus != status || advisorChanged))
            db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = assignedFaculty, SemesterId = placement.SemesterId, Title = "Sinh viên thực tập được phân công", Body = $"Bạn được phân công theo dõi sinh viên trong đợt {placement.Semester.Name}.", Link = "/Lecturer/Internships", CreatedAt = now });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = action switch
        {
            "Duyệt nơi thực tập" => "Đã duyệt nơi thực tập và lưu người hướng dẫn.",
            "Yêu cầu bổ sung hồ sơ" => "Đã yêu cầu sinh viên bổ sung hồ sơ.",
            "Từ chối nơi thực tập" => "Đã từ chối hồ sơ và lưu lý do.",
            _ => "Đã cập nhật giảng viên hướng dẫn."
        };
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> IntroLetter(Guid id, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Include(x => x.Student)
            .Include(x => x.FacultyAdvisor)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (placement is null || !await CanAccessSemesterAsync(db, placement.SemesterId, ct)) return NotFound();
        return View("~/Areas/Student/Views/Internships/IntroLetter.cshtml", placement);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkIntroLetterIssued(Guid id, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id, ct);
        if (placement is null || !await CanAccessSemesterAsync(db, placement.SemesterId, ct)) return NotFound();
        if (!placement.IsApproved)
        { TempData["Error"] = "Chỉ cấp giấy giới thiệu sau khi hồ sơ nơi thực tập được duyệt."; return RedirectToAction(nameof(Index)); }
        if (!placement.Semester.IsActive || placement.Semester.IsArchived)
        { TempData["Error"] = "Đợt đã đóng; không thể cập nhật trạng thái giấy giới thiệu."; return RedirectToAction(nameof(Index)); }
        placement.IntroductionLetterIssuedAt ??= DateTimeOffset.UtcNow;
        placement.IntroductionLetterReference = string.IsNullOrWhiteSpace(placement.IntroductionLetterReference)
            ? $"GT-{placement.Id.ToString("N")[..8].ToUpperInvariant()}" : placement.IntroductionLetterReference;
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã ghi nhận cấp giấy giới thiệu thực tập.";
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> AcceptanceForm(Guid id, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Include(x => x.Student)
            .Include(x => x.FacultyAdvisor)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (placement is null || !await CanAccessSemesterAsync(db, placement.SemesterId, ct)) return NotFound();
        return View("~/Areas/Student/Views/Internships/AcceptanceForm.cshtml", placement);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishEvaluation(Guid id, CancellationToken ct)
    {
        var evaluation = await db.InternshipEvaluations.Include(x => x.Placement).ThenInclude(x => x.Semester).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (evaluation is null || evaluation.Kind == InternshipEvaluatorKind.StudentCompanyReview
            || !evaluation.Placement.Semester.IsActive || evaluation.Placement.Semester.IsArchived
            || !await CanAccessSemesterAsync(db, evaluation.Placement.SemesterId, ct)) return NotFound();
        evaluation.IsPublished = true;
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = evaluation.Placement.StudentId, SemesterId = evaluation.Placement.SemesterId,
            Title = "Đã công bố đánh giá thực tập", Body = "Khoa đã công bố kết quả đánh giá thực tập của bạn.",
            Link = "/Student/Internships/Placement", CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã công bố điểm và thông báo cho sinh viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> PrintEvaluation(Guid id, CancellationToken ct)
    {
        var evaluation = await db.InternshipEvaluations.AsNoTracking()
            .Include(item => item.Placement).ThenInclude(placement => placement.Student)
            .Include(item => item.Placement).ThenInclude(placement => placement.Company)
            .Include(item => item.Placement).ThenInclude(placement => placement.Semester)
            .Include(item => item.Grades).ThenInclude(grade => grade.Criterion)
            .FirstOrDefaultAsync(item => item.Id == id, ct);
        if (evaluation is null || !await CanAccessPlacementAsync(db, evaluation.PlacementId, ct)) return NotFound();
        ViewBag.EvaluatorName = await db.Users.Where(item => item.Id == evaluation.EvaluatorId).Select(item => item.FullName).FirstOrDefaultAsync(ct) ?? "—";
        ViewBag.RubricName = evaluation.RubricId.HasValue
            ? await db.Rubrics.Where(item => item.Id == evaluation.RubricId.Value).Select(item => item.Name).FirstOrDefaultAsync(ct)
            : null;
        ViewData["Title"] = "Phiếu đánh giá thực tập";
        return View(evaluation);
    }
}
