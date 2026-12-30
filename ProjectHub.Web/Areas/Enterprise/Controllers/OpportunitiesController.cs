using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;
using ProjectHub.Web.Services;
using System.IO;

namespace ProjectHub.Web.Areas.Enterprise.Controllers;

[Area("Enterprise")]
[Authorize(Roles = "EnterpriseMentor")]
    public sealed class OpportunitiesController(AppDbContext db, InternshipEvaluationService internshipEvaluations, SemesterEligibilityService eligibility, IWebHostEnvironment environment) : Controller
{
    private async Task<Company?> MyCompany(CancellationToken ct) => await db.Companies.FirstOrDefaultAsync(x => x.AccountUserId == User.GetUserId(), ct);
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Quản lý thực tập";
        ViewData["Section"] = "Thực tập";
        var company = await MyCompany(ct);
        if (company is null) return NotFound();
        ViewBag.Company = company; ViewBag.MentorUserId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;
        ViewBag.Semesters = await db.Semesters.AsNoTracking().Where(x => x.Kind == SemesterKind.Internship
            && x.IsActive && !x.IsArchived && x.RegistrationOpensAt <= now && x.RegistrationClosesAt >= now)
            .OrderBy(x => x.RegistrationClosesAt).ToListAsync(ct);
        var rows = await db.InternshipOpportunities.Include(x => x.Semester)
            .Include(x => x.Applications).ThenInclude(x => x.Student)
            .Include(x => x.Applications).ThenInclude(x => x.Events).ThenInclude(x => x.Actor)
            .Where(x => x.CompanyId == company.Id).OrderByDescending(x => x.StartsAt).ToListAsync(ct);
        var placements = await db.InternshipPlacements.Include(x => x.Student).Include(x => x.Semester).Include(x => x.CompanyMentor)
            .Include(x => x.Events).ThenInclude(x => x.Actor)
            .Where(x => x.CompanyId == company.Id).ToListAsync(ct);
        ViewBag.Placements = placements;
        var placementIds = placements.Select(x => x.Id).ToList();
        ViewBag.WeeklyPlans = await db.InternshipWeeklyPlans.AsNoTracking().Where(item => placementIds.Contains(item.PlacementId))
            .OrderBy(item => item.WeekNumber).ToListAsync(ct);
        ViewBag.Logs = await db.InternshipLogs.Include(x => x.Placement).ThenInclude(x => x.Student)
            .Include(x => x.Placement).ThenInclude(x => x.Semester)
            .Include(x => x.Comments).ThenInclude(x => x.Author)
            .Where(x => placementIds.Contains(x.PlacementId)).OrderByDescending(x => x.WorkDate).ToListAsync(ct);
        ViewBag.Reports = await db.InternshipReports.Include(x => x.Placement).ThenInclude(x => x.Student)
            .Include(x => x.Placement).ThenInclude(x => x.Semester)
            .Include(x => x.Comments).ThenInclude(x => x.Author)
            .Where(x => placementIds.Contains(x.PlacementId)).OrderByDescending(x => x.SubmittedAt).ToListAsync(ct);
        ViewBag.CompanyRubric = await db.Rubrics.AsNoTracking().Include(x => x.Criteria)
            .Where(x => x.IsPublished && x.Purpose == RubricPurpose.InternshipCompany)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadApplicationCv(Guid applicationId, CancellationToken ct)
    {
        var company = await MyCompany(ct);
        if (company is null || !company.IsActive || !company.IsApproved) return Forbid();

        var application = await db.InternshipApplications.AsNoTracking()
            .Where(item => item.Id == applicationId && item.Opportunity.CompanyId == company.Id
                && (item.Status == ApplicationStatus.Pending || item.Status == ApplicationStatus.Interview
                    || item.Status == ApplicationStatus.Accepted))
            .Select(item => new { item.CvStoredFileName, item.Student.UserName })
            .FirstOrDefaultAsync(ct);
        if (application?.CvStoredFileName is not string storedName) return NotFound();

        var extension = Path.GetExtension(storedName).ToLowerInvariant();
        if (extension is not (".pdf" or ".doc" or ".docx")) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "cvs", Path.GetFileName(storedName));
        if (!System.IO.File.Exists(path)) return NotFound();

        Response.Headers.CacheControl = "no-store";
        var contentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            _ => "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
        };
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Tải CV ứng viên",
            EntityType = "Hồ sơ ứng tuyển", EntityId = applicationId.ToString(),
            Details = $"Doanh nghiệp={company.Name}; tệp={extension}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return PhysicalFile(path, contentType, $"CV-{application.UserName ?? "sinh-vien"}{extension}");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OpportunityFormViewModel input, CancellationToken ct)
    {
        var company = await MyCompany(ct);
        if (company is null || !company.IsActive || !company.IsApproved) { TempData["Error"] = "Tài khoản doanh nghiệp chưa được duyệt hoặc đã ngừng hoạt động."; return RedirectToAction(nameof(Index)); }
        var now = DateTimeOffset.UtcNow;
        if (!await db.Semesters.AnyAsync(x => x.Id == input.SemesterId && x.Kind == SemesterKind.Internship
            && x.IsActive && !x.IsArchived && x.RegistrationOpensAt <= now && x.RegistrationClosesAt >= now, ct))
            ModelState.AddModelError(nameof(input.SemesterId), "Đợt thực tập đã đóng đăng ký hoặc không còn hoạt động.");
        if (input.EndsAt <= input.StartsAt) ModelState.AddModelError(nameof(input.EndsAt), "Ngày kết thúc phải sau ngày bắt đầu.");
        if (!ModelState.IsValid) { TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage)); return RedirectToAction(nameof(Index)); }
        db.InternshipOpportunities.Add(new InternshipOpportunity { Id = Guid.NewGuid(), CompanyId = company.Id, SemesterId = input.SemesterId, Title = input.Title.Trim(), Description = input.Description.Trim(), Requirements = input.Requirements, Location = input.Location, Benefits = input.Benefits, Capacity = input.Capacity, StartsAt = input.StartsAt, EndsAt = input.EndsAt, IsApproved = false });
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Tin đã gửi khoa duyệt.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(Guid applicationId, ApplicationStatus status, string feedback, CancellationToken ct)
    {
        var company = await MyCompany(ct);
        if (company is null || !company.IsActive || !company.IsApproved) return Forbid();
        if (status is not (ApplicationStatus.Interview or ApplicationStatus.Accepted or ApplicationStatus.Rejected)) return BadRequest();
        var response = (feedback ?? string.Empty).Trim();
        if (response.Length > 2000) { TempData["Error"] = "Phản hồi tối đa 2.000 ký tự."; return RedirectToAction(nameof(Index)); }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var app = await db.InternshipApplications.Include(x => x.Opportunity).ThenInclude(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == applicationId && x.Opportunity.CompanyId == company.Id, ct);
        if (app is null) return NotFound();
        if (!app.Opportunity.Semester.IsActive || app.Opportunity.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; không thể cập nhật hồ sơ ứng tuyển.";
            return RedirectToAction(nameof(Index));
        }
        var canTransition = app.Status switch
        {
            ApplicationStatus.Pending => status is ApplicationStatus.Interview or ApplicationStatus.Accepted or ApplicationStatus.Rejected,
            ApplicationStatus.Interview => status is ApplicationStatus.Interview or ApplicationStatus.Accepted or ApplicationStatus.Rejected,
            _ => false
        };
        if (!canTransition)
        {
            TempData["Error"] = "Hồ sơ này đã kết thúc và không thể đổi trạng thái.";
            return RedirectToAction(nameof(Index));
        }

        if (status == ApplicationStatus.Accepted)
        {
            if (!app.Opportunity.IsOpen || !app.Opportunity.IsApproved || !app.Opportunity.Semester.IsActive)
            {
                TempData["Error"] = "Đợt hoặc vị trí thực tập đã đóng nên không thể nhận hồ sơ.";
                return RedirectToAction(nameof(Index));
            }
            var semester = app.Opportunity.Semester;
            if (!await eligibility.IsEligibleAsync(app.StudentId, semester, ct))
            {
                TempData["Error"] = "Sinh viên hiện không còn đáp ứng điều kiện của đợt thực tập.";
                return RedirectToAction(nameof(Index));
            }
            var existingPlacement = await db.InternshipPlacements.FirstOrDefaultAsync(x => x.SemesterId == app.Opportunity.SemesterId && x.StudentId == app.StudentId, ct);
            if (existingPlacement is not null && existingPlacement.OpportunityId != app.OpportunityId)
            {
                TempData["Error"] = "Sinh viên đã có hồ sơ thực tập khác trong đợt này.";
                return RedirectToAction(nameof(Index));
            }
            var acceptedCount = await db.InternshipPlacements.CountAsync(x => x.OpportunityId == app.OpportunityId, ct);
            if (acceptedCount >= app.Opportunity.Capacity && existingPlacement is null)
            {
                TempData["Error"] = "Vị trí đã tuyển đủ chỉ tiêu.";
                return RedirectToAction(nameof(Index));
            }
            if (existingPlacement is null)
            {
                var placement = new InternshipPlacement
                {
                    Id = Guid.NewGuid(), SemesterId = app.Opportunity.SemesterId, StudentId = app.StudentId,
                    CompanyId = company.Id, OpportunityId = app.OpportunityId, IsApproved = false,
                    Status = InternshipPlacementStatus.Pending, StartsAt = app.Opportunity.StartsAt, EndsAt = app.Opportunity.EndsAt,
                    PositionTitle = app.Opportunity.Title, JobDescription = app.Opportunity.Description
                };
                placement.Events.Add(new InternshipPlacementEvent
                {
                    Id = Guid.NewGuid(), ActorId = User.GetUserId(), FromStatus = null,
                    ToStatus = InternshipPlacementStatus.Pending, Action = "Doanh nghiệp tiếp nhận hồ sơ",
                    Note = response, CreatedAt = DateTimeOffset.UtcNow
                });
                db.InternshipPlacements.Add(placement);
            }
        }

        var previousStatus = app.Status;
        var now = DateTimeOffset.UtcNow;
        app.Status = status; app.CompanyFeedback = response; app.UpdatedAt = now;
        app.Events.Add(new InternshipApplicationEvent
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), FromStatus = previousStatus, ToStatus = status,
            Action = status switch
            {
                ApplicationStatus.Interview => "Mời phỏng vấn",
                ApplicationStatus.Accepted => "Nhận hồ sơ",
                _ => "Từ chối hồ sơ"
            },
            Note = response, CreatedAt = now
        });
        var message = status == ApplicationStatus.Accepted
            ? $"{app.Opportunity.Title}: doanh nghiệp đã nhận hồ sơ. Chờ khoa duyệt và phân công giảng viên hướng dẫn. {response}"
            : status == ApplicationStatus.Rejected
                ? $"{app.Opportunity.Title}: hồ sơ không được chọn. {response}"
                : $"{app.Opportunity.Title}: doanh nghiệp mời bạn phỏng vấn. {response}";
        db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = app.StudentId, SemesterId = app.Opportunity.SemesterId, Title = status == ApplicationStatus.Accepted ? "Doanh nghiệp đã nhận hồ sơ" : status == ApplicationStatus.Rejected ? "Cập nhật hồ sơ thực tập" : "Mời phỏng vấn thực tập", Body = message, Link = "/Student/Internships", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return RedirectToAction(nameof(Index));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(Guid placementId, Guid rubricId, List<InternshipEvaluationCriterionInput> scores, string comments, bool? employmentOffer, CancellationToken ct)
    {
        var company = await MyCompany(ct);
        var placement = company is null ? null : await db.InternshipPlacements.Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.CompanyId == company.Id && x.CompanyMentorId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null) return Forbid();
        if (!placement.Semester.IsActive || placement.Semester.IsArchived) { TempData["Error"] = "Đợt đã đóng; không thể thay đổi đánh giá."; return RedirectToAction(nameof(Index)); }
        var result = await internshipEvaluations.SaveAsync(placementId, User.GetUserId(), InternshipEvaluatorKind.CompanyMentor, rubricId, scores, comments, employmentOffer, ct);
        TempData[result.Success ? "Status" : "Error"] = result.Success ? result.Message + " Khoa sẽ công bố kết quả." : result.Message;
        return RedirectToAction(nameof(Index));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmLog(Guid id, bool wasAbsent, string feedback, CancellationToken ct)
    {
        var company = await MyCompany(ct); var log = company is null ? null : await db.InternshipLogs.Include(x => x.Placement).ThenInclude(x => x.Semester)
            .Include(x => x.Placement).ThenInclude(x => x.Student)
            .FirstOrDefaultAsync(x => x.Id == id && x.Placement.CompanyId == company.Id && x.Placement.CompanyMentorId == User.GetUserId() && x.Placement.IsApproved, ct);
        if (log is null) return NotFound();
        if (!log.Placement.Semester.IsActive || log.Placement.Semester.IsArchived) { TempData["Error"] = "Đợt đã đóng; không thể sửa nhật ký."; return RedirectToAction(nameof(Index)); }
        if (log.IsAttendanceConfirmed) { TempData["Error"] = "Nhật ký này đã được xác nhận."; return RedirectToAction(nameof(Index)); }
        var note = (feedback ?? string.Empty).Trim();
        if (note.Length > 2000) { TempData["Error"] = "Nhận xét tối đa 2.000 ký tự."; return RedirectToAction(nameof(Index)); }
        var now = DateTimeOffset.UtcNow;
        log.IsAttendanceConfirmed = true; log.WasAbsent = wasAbsent; log.ConfirmedById = User.GetUserId(); log.ConfirmedAt = now; log.Feedback = note;
        var attendanceText = wasAbsent ? "Vắng mặt" : "Có mặt";
        var notificationBody = $"Doanh nghiệp đã xác nhận bạn {(wasAbsent ? "vắng mặt" : "có mặt")} ngày {log.WorkDate:dd/MM/yyyy}.";
        db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = log.Placement.StudentId, SemesterId = log.Placement.SemesterId, Title = wasAbsent ? "Xác nhận vắng thực tập" : "Xác nhận chuyên cần", Body = notificationBody, Link = "/Student/Internships/Placement", CreatedAt = now });
        if (log.Placement.FacultyAdvisorId is Guid advisorId)
            db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = advisorId, SemesterId = log.Placement.SemesterId, Title = wasAbsent ? "Sinh viên vắng thực tập" : "Cập nhật chuyên cần", Body = $"{log.Placement.Student.FullName} được doanh nghiệp xác nhận {attendanceText.ToLowerInvariant()} ngày {log.WorkDate:dd/MM/yyyy}.", Link = "/Lecturer/Internships", CreatedAt = now });
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Xác nhận chuyên cần thực tập", EntityType = nameof(InternshipLog), EntityId = log.Id.ToString(), Details = $"Trạng thái={attendanceText}; ngày={log.WorkDate:yyyy-MM-dd}", RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = now });
        await db.SaveChangesAsync(ct); TempData["Status"] = wasAbsent ? "Đã ghi nhận sinh viên vắng mặt và gửi thông báo." : "Đã xác nhận sinh viên có mặt."; return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmAcceptance(Guid placementId, CancellationToken ct)
    {
        var company = await MyCompany(ct);
        var placement = company is null ? null : await db.InternshipPlacements.Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == placementId && item.CompanyId == company.Id
                && item.CompanyMentorId == User.GetUserId(), ct);
        if (placement is null) return NotFound();
        if (!placement.Semester.IsActive || placement.Semester.IsArchived)
        { TempData["Error"] = "Đợt đã đóng; không thể cập nhật xác nhận."; return RedirectToAction(nameof(Index)); }
        if (placement.AcceptanceConfirmedAt.HasValue)
        { TempData["Error"] = "Giấy tiếp nhận đã được xác nhận."; return RedirectToAction(nameof(Index)); }
        placement.AcceptanceConfirmedByCompanyId = User.GetUserId();
        placement.AcceptanceConfirmedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã xác nhận tiếp nhận sinh viên thực tập.";
        return RedirectToAction(nameof(Index));
    }
}
