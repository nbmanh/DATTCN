using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Data;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class InternshipsController(AppDbContext db, SemesterEligibilityService eligibility, IWebHostEnvironment environment, InternshipFinalGradeService finalGrades, UserManager<AppUser> users) : Controller
{
    public async Task<IActionResult> Index(string? q, string? industry, string? location, Guid? semesterId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var studentId = User.GetUserId();
        var student = await db.Users.AsNoTracking().Where(x => x.Id == studentId).Select(x => new
        {
            x.Department,
            Major = x.StudentProfile == null ? "" : x.StudentProfile.Major,
            GPA = x.StudentProfile == null ? (decimal?)null : x.StudentProfile.GPA,
            CompletedCredits = x.StudentProfile == null ? (int?)null : x.StudentProfile.CompletedCredits,
            CvStoredFileName = x.StudentProfile == null ? null : x.StudentProfile.CvStoredFileName
        }).FirstAsync(ct);
        ViewBag.HasCv = !string.IsNullOrWhiteSpace(student.CvStoredFileName);
        var eligibleSemesters = await OpenInternshipSemestersAsync(studentId, ct);
        var historySemesterIds = await db.InternshipPlacements.AsNoTracking().Where(item => item.StudentId == studentId)
            .Select(item => item.SemesterId)
            .Union(db.InternshipApplications.AsNoTracking().Where(item => item.StudentId == studentId)
                .Select(item => item.Opportunity.SemesterId)).Distinct().ToListAsync(ct);
        var historySemesters = await db.Semesters.AsNoTracking().Where(item => historySemesterIds.Contains(item.Id))
            .ToListAsync(ct);
        var semesterOptions = eligibleSemesters.Concat(historySemesters.Where(history => eligibleSemesters.All(open => open.Id != history.Id)))
            .OrderByDescending(item => item.IsActive && !item.IsArchived).ThenByDescending(item => item.AcademicYear)
            .ThenBy(item => item.Name).ToList();
        Guid? selectedSemesterId = semesterId.HasValue && semesterOptions.Any(item => item.Id == semesterId.Value)
            ? semesterId : semesterOptions.FirstOrDefault(item => eligibleSemesters.Any(open => open.Id == item.Id))?.Id
                ?? semesterOptions.FirstOrDefault()?.Id;
        ViewBag.Semesters = semesterOptions.Select(item => new SelectListItem(
            $"{item.Name} · {item.CourseName} · {item.CohortName}", item.Id.ToString(), item.Id == selectedSemesterId)).ToList();
        ViewBag.SemesterId = selectedSemesterId;
        var eligibleSemesterIds = selectedSemesterId.HasValue && eligibleSemesters.Any(item => item.Id == selectedSemesterId.Value)
            ? new[] { selectedSemesterId.Value } : Array.Empty<Guid>();
        ViewBag.CanApply = eligibleSemesterIds.Length > 0;
        var query = db.InternshipOpportunities.Include(x => x.Company).Include(x => x.Semester)
            .Where(x => x.IsOpen && x.IsApproved && x.Company.IsApproved && x.Company.IsActive
                && x.Semester.IsActive && !x.Semester.IsArchived && x.Semester.Kind == SemesterKind.Internship
                && x.Semester.RegistrationOpensAt <= now && x.Semester.RegistrationClosesAt >= now
                && eligibleSemesterIds.Contains(x.SemesterId))
            .Where(x => (!x.Semester.MinimumGpa.HasValue || x.Semester.MinimumGpa <= student.GPA) && (!x.Semester.MinimumCredits.HasValue || x.Semester.MinimumCredits <= student.CompletedCredits)
                && (x.Semester.Department == "" || x.Semester.Department == student.Department) && (x.Semester.Major == "" || x.Semester.Major == student.Major)
                && !db.InternshipPlacements.Any(p => p.SemesterId == x.SemesterId && p.StudentId == studentId))
            .Where(x => !x.Applications.Any(a => a.Status == ApplicationStatus.Accepted) || x.Applications.Count(a => a.Status == ApplicationStatus.Accepted) < x.Capacity);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(x => x.Title.Contains(q) || x.Description.Contains(q) || x.Requirements.Contains(q) || x.Company.Name.Contains(q));
        if (!string.IsNullOrWhiteSpace(industry)) query = query.Where(x => x.Company.Industry == industry);
        if (!string.IsNullOrWhiteSpace(location)) query = query.Where(x => x.Location.Contains(location));
        var industries = await db.InternshipOpportunities.Where(x => x.IsApproved && x.Company.IsApproved && x.Company.IsActive
                && x.Semester.IsActive && !x.Semester.IsArchived && x.Semester.Kind == SemesterKind.Internship
                && x.Semester.RegistrationOpensAt <= now && x.Semester.RegistrationClosesAt >= now)
            .Select(x => x.Company.Industry).Where(x => x != "").Distinct().OrderBy(x => x).ToListAsync(ct);
        ViewBag.Industries = industries; ViewBag.Query = q; ViewBag.Industry = industry; ViewBag.Location = location;
        var opportunities = await query.OrderBy(x => x.Company.Name).ThenBy(x => x.Title).ToListAsync(ct);
        ViewBag.AppliedIds = await db.InternshipApplications.Where(x => x.StudentId == studentId && x.Status != ApplicationStatus.Withdrawn).Select(x => x.OpportunityId).ToListAsync(ct);
        ViewBag.MyApplications = await db.InternshipApplications.AsNoTracking()
            .Include(x => x.Opportunity).ThenInclude(x => x.Company)
            .Include(x => x.Opportunity).ThenInclude(x => x.Semester)
            .Include(x => x.Events).ThenInclude(x => x.Actor)
            .Where(x => x.StudentId == studentId && selectedSemesterId != null && x.Opportunity.SemesterId == selectedSemesterId)
            .OrderByDescending(x => x.AppliedAt)
            .Take(100)
            .ToListAsync(ct);
        ViewBag.MyPlacement = await db.InternshipPlacements.Include(x => x.Company).Include(x => x.Semester).Include(x => x.FacultyAdvisor)
            .Include(x => x.Events).ThenInclude(x => x.Actor)
            .Where(x => x.StudentId == studentId && selectedSemesterId != null && x.SemesterId == selectedSemesterId)
            .OrderByDescending(x => x.Semester.IsActive)
            .ThenByDescending(x => x.IsApproved)
            .FirstOrDefaultAsync(ct);
        ViewData["Nav"] = "internships"; ViewData["Title"] = "Thực tập"; ViewData["Section"] = "Thực tập";
        return View(opportunities);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(Guid opportunityId, string? coverNote, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var cvStoredFileName = await db.StudentProfiles.AsNoTracking()
            .Where(profile => profile.UserId == studentId)
            .Select(profile => profile.CvStoredFileName)
            .FirstOrDefaultAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var note = (coverNote ?? string.Empty).Trim();
        if (note.Length > 2000) { TempData["Error"] = "Ghi chú ứng tuyển tối đa 2.000 ký tự."; return RedirectToAction(nameof(Index)); }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var opportunity = await db.InternshipOpportunities.Include(x => x.Company).Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == opportunityId && x.IsOpen && x.IsApproved && x.Company.IsApproved && x.Company.IsActive
                && x.Semester.IsActive && !x.Semester.IsArchived && x.Semester.Kind == SemesterKind.Internship
                && x.Semester.RegistrationOpensAt <= now && x.Semester.RegistrationClosesAt >= now, ct);
        if (opportunity is null) { TempData["Error"] = "Tin thực tập đã đóng hoặc chưa được duyệt."; return RedirectToAction(nameof(Index)); }
        if (!await eligibility.IsEligibleAsync(studentId, opportunity.Semester, ct))
        { TempData["Error"] = "Bạn chưa đáp ứng điều kiện của đợt thực tập này."; return RedirectToAction(nameof(Index)); }
        if (await db.InternshipPlacements.AnyAsync(x => x.SemesterId == opportunity.SemesterId && x.StudentId == studentId, ct))
        { TempData["Error"] = "Bạn đã có hồ sơ thực tập trong đợt này."; return RedirectToAction(nameof(Index)); }
        if (await db.InternshipPlacements.CountAsync(x => x.OpportunityId == opportunity.Id, ct) >= opportunity.Capacity)
        { TempData["Error"] = "Vị trí đã tuyển đủ chỉ tiêu."; return RedirectToAction(nameof(Index)); }
        var existingApplication = await db.InternshipApplications.FirstOrDefaultAsync(x => x.OpportunityId == opportunityId && x.StudentId == studentId, ct);
        if (existingApplication is not null && existingApplication.Status != ApplicationStatus.Withdrawn)
        { TempData["Error"] = "Bạn đã ứng tuyển tin này."; return RedirectToAction(nameof(Index)); }
        var nextRank = (await db.InternshipApplications.Where(x => x.StudentId == studentId
                && x.Opportunity.SemesterId == opportunity.SemesterId && x.Status != ApplicationStatus.Withdrawn)
            .MaxAsync(x => (int?)x.PreferenceRank, ct) ?? 0) + 1;
        if (existingApplication is null)
        {
            existingApplication = new InternshipApplication
            {
                Id = Guid.NewGuid(), OpportunityId = opportunityId, StudentId = studentId,
                CoverNote = note, CvStoredFileName = cvStoredFileName, AppliedAt = now, PreferenceRank = nextRank
            };
            db.InternshipApplications.Add(existingApplication);
            existingApplication.Events.Add(new InternshipApplicationEvent
            {
                Id = Guid.NewGuid(), ActorId = studentId, FromStatus = null, ToStatus = ApplicationStatus.Pending,
                Action = "Gửi hồ sơ", Note = note, CreatedAt = now
            });
        }
        else
        {
            var previousStatus = existingApplication.Status;
            existingApplication.CoverNote = note;
            existingApplication.CvStoredFileName = cvStoredFileName;
            existingApplication.Status = ApplicationStatus.Pending;
            existingApplication.CompanyFeedback = string.Empty;
            existingApplication.AppliedAt = now;
            existingApplication.UpdatedAt = now;
            existingApplication.Events.Add(new InternshipApplicationEvent
            {
                Id = Guid.NewGuid(), ActorId = studentId, FromStatus = previousStatus, ToStatus = ApplicationStatus.Pending,
                Action = "Gửi lại hồ sơ", Note = note, CreatedAt = now
            });
        }
        if (opportunity.Company.AccountUserId is Guid companyUserId) db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = companyUserId, SemesterId = opportunity.SemesterId, Title = "Hồ sơ ứng tuyển mới", Body = $"Có hồ sơ mới cho vị trí {opportunity.Title}.", Link = "/Enterprise/Opportunities", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã gửi hồ sơ ứng tuyển."; return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid applicationId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var application = await db.InternshipApplications.Include(x => x.Opportunity).ThenInclude(x => x.Company)
            .Include(x => x.Opportunity).ThenInclude(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == applicationId && x.StudentId == User.GetUserId(), ct);
        if (application is null) return NotFound();
        if (!application.Opportunity.Semester.IsActive || application.Opportunity.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; hồ sơ chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (application.Status is not (ApplicationStatus.Pending or ApplicationStatus.Interview))
        {
            TempData["Error"] = "Chỉ có thể rút hồ sơ đang chờ xử lý hoặc mời phỏng vấn.";
            return RedirectToAction(nameof(Index));
        }
        var previousStatus = application.Status;
        var now = DateTimeOffset.UtcNow;
        application.Status = ApplicationStatus.Withdrawn;
        application.UpdatedAt = now;
        application.Events.Add(new InternshipApplicationEvent
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), FromStatus = previousStatus,
            ToStatus = ApplicationStatus.Withdrawn, Action = "Rút hồ sơ", Note = "Sinh viên chủ động rút hồ sơ.", CreatedAt = now
        });
        if (application.Opportunity.Company.AccountUserId is Guid companyUserId)
            db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = companyUserId, SemesterId = application.Opportunity.SemesterId, Title = "Sinh viên đã rút hồ sơ", Body = $"Sinh viên đã rút hồ sơ ứng tuyển vị trí {application.Opportunity.Title}.", Link = "/Enterprise/Opportunities", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã rút hồ sơ ứng tuyển.";
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> SelfPlacement(CancellationToken ct)
    {
        var semesters = await OpenInternshipSemestersAsync(User.GetUserId(), ct);
        if (semesters.Count == 0)
        {
            TempData["Error"] = "Hiện không có đợt thực tập đang nhận đăng ký.";
            return RedirectToAction(nameof(Index));
        }
        ViewBag.Semesters = semesters;
        return View(new SelfPlacementViewModel { SemesterId = semesters.FirstOrDefault()?.Id ?? Guid.Empty,
            StartsAt = DateTime.Today, EndsAt = DateTime.Today.AddMonths(3) });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SelfPlacement(SelfPlacementViewModel input, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == input.SemesterId && x.Kind == SemesterKind.Internship
            && x.IsActive && !x.IsArchived && x.RegistrationOpensAt <= now && x.RegistrationClosesAt >= now, ct);
        if (semester is null) ModelState.AddModelError(nameof(input.SemesterId), "Đợt thực tập không hợp lệ.");
        if (input.EndsAt <= input.StartsAt) ModelState.AddModelError(nameof(input.EndsAt), "Ngày kết thúc phải sau ngày bắt đầu.");
        if (semester is not null && (input.EndsAt.Date - input.StartsAt.Date).TotalDays + 1 < semester.RequiredInternshipWeeks * 7)
            ModelState.AddModelError(nameof(input.EndsAt), $"Thời gian thực tập cần tối thiểu {semester.RequiredInternshipWeeks} tuần.");
        if (input.AcceptanceLetter is not null && !await IsValidAcceptanceLetterAsync(input.AcceptanceLetter, ct))
            ModelState.AddModelError(nameof(input.AcceptanceLetter), "Giấy tiếp nhận phải là tệp PDF hoặc Word, tối đa 10 MB.");
        if (!ModelState.IsValid) { ViewBag.Semesters = await OpenInternshipSemestersAsync(User.GetUserId(), ct); return View(input); }
        var company = new Company { Id = Guid.NewGuid(), Name = input.CompanyName.Trim(), Industry = input.Industry.Trim(), TaxCode = input.CompanyTaxCode.Trim(), Address = input.CompanyAddress.Trim(), ContactName = input.ContactName.Trim(), ContactEmail = input.ContactEmail.Trim(), ContactPhone = input.ContactPhone.Trim(), CreatedAt = DateTimeOffset.UtcNow, IsApproved = false };
        var studentId = User.GetUserId();
        if (semester is null || !await eligibility.IsEligibleAsync(studentId, semester, ct))
        {
            ModelState.AddModelError(string.Empty, "Bạn chưa đáp ứng điều kiện của đợt thực tập này.");
            ViewBag.Semesters = await OpenInternshipSemestersAsync(studentId, ct);
            return View(input);
        }
        if (await db.InternshipPlacements.AnyAsync(x => x.SemesterId == input.SemesterId && x.StudentId == studentId, ct))
        { ModelState.AddModelError(string.Empty, "Bạn đã có hồ sơ thực tập trong đợt này."); ViewBag.Semesters = await OpenInternshipSemestersAsync(studentId, ct); return View(input); }
        if (await db.InternshipApplications.AnyAsync(x => x.StudentId == studentId && x.Opportunity.SemesterId == input.SemesterId && x.Status != ApplicationStatus.Withdrawn, ct))
        { ModelState.AddModelError(string.Empty, "Hãy rút các hồ sơ ứng tuyển đang mở trước khi khai báo đơn vị tự liên hệ."); ViewBag.Semesters = await OpenInternshipSemestersAsync(studentId, ct); return View(input); }
        db.Companies.Add(company);
        var placement = new InternshipPlacement
        {
            Id = Guid.NewGuid(), SemesterId = input.SemesterId, StudentId = studentId,
            CompanyId = company.Id, IsSelfArranged = true, Plan = input.Plan.Trim(), IsApproved = false,
            PositionTitle = input.PositionTitle.Trim(), JobDescription = input.JobDescription.Trim(),
            StartsAt = new DateTimeOffset(input.StartsAt.Date, TimeSpan.Zero), EndsAt = new DateTimeOffset(input.EndsAt.Date, TimeSpan.Zero),
            Status = InternshipPlacementStatus.Pending
        };
        if (input.AcceptanceLetter is not null)
        {
            var saved = await StoreAcceptanceLetterAsync(input.AcceptanceLetter, ct);
            placement.AcceptanceLetterStoredFileName = saved.StoredName;
            placement.AcceptanceLetterOriginalFileName = saved.OriginalName;
            placement.AcceptanceLetterUploadedAt = now;
        }
        placement.Events.Add(new InternshipPlacementEvent
        {
            Id = Guid.NewGuid(), ActorId = studentId, FromStatus = null, ToStatus = InternshipPlacementStatus.Pending,
            Action = "Khai báo đơn vị tự tìm", Note = "Đơn vị thực tập đã gửi đến khoa xét duyệt.", CreatedAt = now
        });
        db.InternshipPlacements.Add(placement);
        await db.SaveChangesAsync(ct); TempData["Status"] = "Đã gửi đơn vị tự tìm để khoa xét duyệt."; return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResubmitPlacement(Guid id, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(item => item.Company).Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id && item.StudentId == User.GetUserId()
                && item.Status == InternshipPlacementStatus.NeedsSupplement, ct);
        if (placement is null || placement.Semester.IsArchived || !placement.Semester.IsActive) return NotFound();
        ViewBag.Semesters = new[] { placement.Semester };
        ViewBag.CanEditCompany = placement.IsSelfArranged;
        return View("SelfPlacement", new SelfPlacementViewModel
        {
            PlacementId = placement.Id, IsSelfArranged = placement.IsSelfArranged,
            SemesterId = placement.SemesterId, CompanyName = placement.Company.Name,
            Industry = placement.Company.Industry, ContactName = placement.Company.ContactName,
            ContactEmail = placement.Company.ContactEmail, CompanyTaxCode = placement.Company.TaxCode,
            CompanyAddress = placement.Company.Address, ContactPhone = placement.Company.ContactPhone,
            PositionTitle = placement.PositionTitle, JobDescription = placement.JobDescription,
            StartsAt = placement.StartsAt?.UtcDateTime.Date ?? DateTime.Today,
            EndsAt = placement.EndsAt?.UtcDateTime.Date ?? DateTime.Today.AddMonths(3), Plan = placement.Plan
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResubmitPlacement(SelfPlacementViewModel input, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(item => item.Company).Include(item => item.Semester)
            .Include(item => item.Student).Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == input.PlacementId && item.StudentId == User.GetUserId()
                && item.Status == InternshipPlacementStatus.NeedsSupplement, ct);
        if (placement is null || placement.Semester.IsArchived || !placement.Semester.IsActive) return NotFound();
        if (input.SemesterId != placement.SemesterId)
            ModelState.AddModelError(nameof(input.SemesterId), "Không thể chuyển hồ sơ sang đợt khác khi bổ sung.");
        if (input.EndsAt <= input.StartsAt) ModelState.AddModelError(nameof(input.EndsAt), "Ngày kết thúc phải sau ngày bắt đầu.");
        if ((input.EndsAt.Date - input.StartsAt.Date).TotalDays + 1 < placement.Semester.RequiredInternshipWeeks * 7)
            ModelState.AddModelError(nameof(input.EndsAt), $"Thời gian thực tập cần tối thiểu {placement.Semester.RequiredInternshipWeeks} tuần.");
        if (input.AcceptanceLetter is not null && !await IsValidAcceptanceLetterAsync(input.AcceptanceLetter, ct))
            ModelState.AddModelError(nameof(input.AcceptanceLetter), "Giấy tiếp nhận phải là tệp PDF hoặc Word, tối đa 10 MB.");
        if (!ModelState.IsValid)
        {
            ViewBag.Semesters = new[] { placement.Semester };
            ViewBag.CanEditCompany = placement.IsSelfArranged;
            return View("SelfPlacement", input);
        }

        if (placement.IsSelfArranged)
        {
            placement.Company.Name = input.CompanyName.Trim();
            placement.Company.Industry = input.Industry.Trim();
            placement.Company.ContactName = input.ContactName.Trim();
            placement.Company.ContactEmail = input.ContactEmail.Trim();
            placement.Company.TaxCode = input.CompanyTaxCode.Trim();
            placement.Company.Address = input.CompanyAddress.Trim();
            placement.Company.ContactPhone = input.ContactPhone.Trim();
            placement.PositionTitle = input.PositionTitle.Trim();
            placement.JobDescription = input.JobDescription.Trim();
            placement.StartsAt = new DateTimeOffset(input.StartsAt.Date, TimeSpan.Zero);
            placement.EndsAt = new DateTimeOffset(input.EndsAt.Date, TimeSpan.Zero);
        }
        if (input.AcceptanceLetter is not null)
        {
            var saved = await StoreAcceptanceLetterAsync(input.AcceptanceLetter, ct);
            placement.AcceptanceLetterStoredFileName = saved.StoredName;
            placement.AcceptanceLetterOriginalFileName = saved.OriginalName;
            placement.AcceptanceLetterUploadedAt = DateTimeOffset.UtcNow;
        }
        placement.Plan = input.Plan.Trim();
        var now = DateTimeOffset.UtcNow;
        placement.Status = InternshipPlacementStatus.Pending;
        placement.IsApproved = false;
        placement.Events.Add(new InternshipPlacementEvent
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), FromStatus = InternshipPlacementStatus.NeedsSupplement,
            ToStatus = InternshipPlacementStatus.Pending, Action = "Sinh viên bổ sung hồ sơ",
            Note = "Đã cập nhật thông tin và gửi lại để khoa xem xét.", CreatedAt = now
        });
        await NotifyPlacementManagersAsync(placement.SemesterId, placement.Semester.Department, placement.Student.FullName, ct);
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã gửi lại hồ sơ thực tập để khoa xem xét.";
        return RedirectToAction(nameof(Index));
    }

    private async Task NotifyPlacementManagersAsync(Guid semesterId, string department, string studentName, CancellationToken ct)
    {
        var recipients = new Dictionary<Guid, AppUser>();
        foreach (var role in new[] { "Admin", "TrainingManager" })
            foreach (var user in await users.GetUsersInRoleAsync(role))
                if (user.IsActive) recipients[user.Id] = user;
        foreach (var user in await users.GetUsersInRoleAsync("DepartmentHead"))
            if (user.IsActive && !string.IsNullOrWhiteSpace(department)
                && string.Equals(user.Department?.Trim(), department.Trim(), StringComparison.OrdinalIgnoreCase))
                recipients[user.Id] = user;

        var now = DateTimeOffset.UtcNow;
        foreach (var user in recipients.Values)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = user.Id, SemesterId = semesterId,
                Title = "Sinh viên đã bổ sung hồ sơ thực tập", Body = $"{studentName} đã gửi lại hồ sơ để khoa xem xét.",
                Link = "/Admin/Internships", CreatedAt = now
            });
    }

    private async Task<List<Semester>> OpenInternshipSemestersAsync(Guid studentId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var semesters = await db.Semesters.AsNoTracking().Where(item => item.IsActive && !item.IsArchived
                && item.Kind == SemesterKind.Internship
                && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now)
            .OrderBy(item => item.RegistrationClosesAt).ToListAsync(ct);
        var eligible = new List<Semester>();
        foreach (var semester in semesters)
            if (await eligibility.IsEligibleAsync(studentId, semester, ct)) eligible.Add(semester);
        return eligible;
    }

    [HttpGet]
    public async Task<IActionResult> Placement(CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(x => x.Company).Include(x => x.Semester).Include(x => x.Opportunity).Include(x => x.FacultyAdvisor).Include(x => x.Student).Include(x => x.WeeklyPlans).Include(x => x.LogWeeks)
            .Where(x => x.StudentId == User.GetUserId() && x.IsApproved)
            .OrderByDescending(x => x.Semester.IsActive)
            .ThenByDescending(x => x.Semester.AcademicYear)
            .FirstOrDefaultAsync(ct);
        if (placement is null) return NotFound();
        var logs = await db.InternshipLogs.Include(x => x.Comments).ThenInclude(x => x.Author)
            .Where(x => x.PlacementId == placement.Id).OrderByDescending(x => x.WorkDate).ToListAsync(ct);
        ViewBag.Logs = logs;
        var missingLogWeeks = InternshipLogWeekScheduler.CreateMissingWeeks(placement,
            placement.LogWeeks.Select(item => item.WeekNumber).ToList());
        if (missingLogWeeks.Count > 0)
        {
            db.InternshipLogWeeks.AddRange(missingLogWeeks);
            await db.SaveChangesAsync(ct);
            placement.LogWeeks = placement.LogWeeks.Concat(missingLogWeeks).ToList();
        }
        ViewBag.LogWeeks = placement.LogWeeks.OrderBy(item => item.WeekNumber).Select(week => new InternshipLogWeekProgress(
            week.WeekNumber, week.StartsOn, week.EndsOn,
            logs.Count(log => log.WorkDate >= week.StartsOn && log.WorkDate <= week.EndsOn))).ToList();
        ViewBag.Reports = await db.InternshipReports.Include(x => x.Comments).ThenInclude(x => x.Author)
            .Where(x => x.PlacementId == placement.Id).OrderBy(x => x.Kind).ThenBy(x => x.PeriodLabel).ThenByDescending(x => x.VersionNumber).ToListAsync(ct);
        ViewBag.Evaluations = await db.InternshipEvaluations.AsNoTracking()
            .Include(x => x.Grades).ThenInclude(x => x.Criterion)
            .Where(x => x.PlacementId == placement.Id && x.IsPublished && x.Kind != InternshipEvaluatorKind.StudentCompanyReview)
            .OrderBy(x => x.Kind).ToListAsync(ct);
        var evaluations = (IReadOnlyList<InternshipEvaluation>)ViewBag.Evaluations;
        var finalGrade = await finalGrades.GetForPlacementAsync(placement.Id, ct);
        ViewBag.PublishedFinalScore = finalGrade?.FinalScore;
        ViewBag.FinalGradeStatus = finalGrade?.Status ?? "Chưa có kết quả tổng hợp";
        return View(placement);
    }

    [HttpGet]
    public async Task<IActionResult> PrintDiary(Guid placementId, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.AsNoTracking()
            .Include(item => item.Student).Include(item => item.Company).Include(item => item.Semester)
            .Include(item => item.FacultyAdvisor).Include(item => item.WeeklyPlans)
            .FirstOrDefaultAsync(item => item.Id == placementId && item.StudentId == User.GetUserId() && item.IsApproved, ct);
        if (placement is null) return NotFound();
        ViewBag.Logs = await db.InternshipLogs.AsNoTracking().Where(item => item.PlacementId == placement.Id)
            .OrderBy(item => item.WorkDate).ToListAsync(ct);
        ViewData["Title"] = "Nhật ký thực tập";
        return View(placement);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCompanyMentor(Guid placementId, string contactName, string? contactEmail, string? contactPhone, string? positionTitle, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var placement = await db.InternshipPlacements
            .Include(x => x.Semester)
            .Include(x => x.Company)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.StudentId == studentId, ct);
        if (placement is null || !placement.Semester.IsActive || placement.Semester.IsArchived)
            return NotFound();

        var mentorName = (contactName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(mentorName) || mentorName.Length > 150)
        {
            TempData["Error"] = "Vui lòng nhập họ tên người hướng dẫn tại công ty (tối đa 150 ký tự).";
            return RedirectToAction(nameof(Placement));
        }

        placement.CompanyMentorName = mentorName;
        placement.CompanyMentorEmail = (contactEmail ?? string.Empty).Trim();
        placement.CompanyMentorPhone = (contactPhone ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(positionTitle))
            placement.PositionTitle = positionTitle.Trim();

        db.InternshipPlacementEvents.Add(new InternshipPlacementEvent
        {
            Id = Guid.NewGuid(),
            PlacementId = placement.Id,
            ActorId = studentId,
            FromStatus = placement.Status,
            ToStatus = placement.Status,
            Action = "Khai báo người hướng dẫn tại công ty",
            Note = $"{mentorName}{(string.IsNullOrWhiteSpace(contactEmail) ? "" : $" · {contactEmail.Trim()}")}{(string.IsNullOrWhiteSpace(contactPhone) ? "" : $" · {contactPhone.Trim()}")}",
            CreatedAt = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã cập nhật thông tin người hướng dẫn tại công ty thực tập.";
        return RedirectToAction(nameof(Placement));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePlan(Guid placementId, string? plan, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.StudentId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null || !placement.Semester.IsActive || placement.Semester.IsArchived) return NotFound();
        var value = (plan ?? string.Empty).Trim();
        if (value.Length > 10000) { TempData["Error"] = "Kế hoạch thực tập tối đa 10.000 ký tự."; return RedirectToAction(nameof(Placement)); }
        placement.Plan = value; await db.SaveChangesAsync(ct); TempData["Status"] = "Đã lưu kế hoạch thực tập."; return RedirectToAction(nameof(Placement));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveWeeklyPlan(InternshipWeeklyPlanInput input, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var placement = await db.InternshipPlacements.Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == input.PlacementId && item.StudentId == studentId && item.IsApproved, ct);
        if (placement is null || !placement.Semester.IsActive || placement.Semester.IsArchived) return NotFound();

        var datesValid = input.StartsOn != default && input.EndsOn >= input.StartsOn
            && (!placement.StartsAt.HasValue || input.StartsOn >= DateOnly.FromDateTime(placement.StartsAt.Value.Date))
            && (!placement.EndsAt.HasValue || input.EndsOn <= DateOnly.FromDateTime(placement.EndsAt.Value.Date));
        if (string.IsNullOrWhiteSpace(input.Goal)) ModelState.AddModelError(nameof(input.Goal), "Nhập mục tiêu tuần.");
        if (string.IsNullOrWhiteSpace(input.Activities)) ModelState.AddModelError(nameof(input.Activities), "Nhập công việc dự kiến.");
        if (string.IsNullOrWhiteSpace(input.ExpectedOutcome)) ModelState.AddModelError(nameof(input.ExpectedOutcome), "Nhập kết quả dự kiến.");
        if (!ModelState.IsValid || !datesValid)
        {
            TempData["Error"] = datesValid
                ? string.Join(" ", ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage))
                : "Ngày trong kế hoạch phải hợp lệ và nằm trong thời gian thực tập đã đăng ký.";
            return RedirectToAction(nameof(Placement));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var weeklyPlan = input.Id is Guid planId
            ? await db.InternshipWeeklyPlans.FirstOrDefaultAsync(item => item.Id == planId && item.PlacementId == placement.Id, ct)
            : await db.InternshipWeeklyPlans.FirstOrDefaultAsync(item => item.PlacementId == placement.Id && item.WeekNumber == input.WeekNumber, ct);
        if (input.Id.HasValue && weeklyPlan is null) return NotFound();
        var currentWeeklyPlanId = weeklyPlan?.Id ?? Guid.Empty;
        if (await db.InternshipWeeklyPlans.AnyAsync(item => item.PlacementId == placement.Id
                && item.WeekNumber == input.WeekNumber && item.Id != currentWeeklyPlanId, ct))
        {
            TempData["Error"] = "Tuần này đã có kế hoạch. Hãy cập nhật kế hoạch hiện có.";
            return RedirectToAction(nameof(Placement));
        }
        if (await db.InternshipWeeklyPlans.AnyAsync(item => item.PlacementId == placement.Id
                && item.Id != currentWeeklyPlanId && item.StartsOn <= input.EndsOn && item.EndsOn >= input.StartsOn, ct))
        {
            TempData["Error"] = "Khoảng ngày này đang trùng với kế hoạch của tuần khác.";
            return RedirectToAction(nameof(Placement));
        }

        if (weeklyPlan is null)
        {
            weeklyPlan = new InternshipWeeklyPlan
            {
                Id = Guid.NewGuid(), PlacementId = placement.Id,
                Goal = input.Goal.Trim(), Activities = input.Activities.Trim(), ExpectedOutcome = input.ExpectedOutcome.Trim()
            };
            db.InternshipWeeklyPlans.Add(weeklyPlan);
        }
        weeklyPlan.WeekNumber = input.WeekNumber;
        weeklyPlan.StartsOn = input.StartsOn;
        weeklyPlan.EndsOn = input.EndsOn;
        weeklyPlan.Goal = input.Goal.Trim();
        weeklyPlan.Activities = input.Activities.Trim();
        weeklyPlan.ExpectedOutcome = input.ExpectedOutcome.Trim();
        weeklyPlan.UpdatedAt = DateTimeOffset.UtcNow;
        if (placement.FacultyAdvisorId is Guid advisorId)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = advisorId, SemesterId = placement.SemesterId,
                Title = "Sinh viên cập nhật kế hoạch thực tập",
                Body = $"{(await db.Users.Where(user => user.Id == studentId).Select(user => user.FullName).FirstOrDefaultAsync(ct))}: tuần {input.WeekNumber}.",
                Link = "/Lecturer/Internships", CreatedAt = weeklyPlan.UpdatedAt
            });
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Kế hoạch vừa được cập nhật. Tải lại trang rồi thử lại.";
            return RedirectToAction(nameof(Placement));
        }
        TempData["Status"] = $"Đã lưu kế hoạch tuần {input.WeekNumber}.";
        return RedirectToAction(nameof(Placement));
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddLog(Guid placementId, InternshipLogInput input, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.StudentId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null || !placement.Semester.IsActive || placement.Semester.IsArchived) return NotFound();
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (!ModelState.IsValid || input.WorkDate == default || input.WorkDate > today || (placement.StartsAt.HasValue && input.WorkDate < DateOnly.FromDateTime(placement.StartsAt.Value.Date))
            || (placement.EndsAt.HasValue && input.WorkDate > DateOnly.FromDateTime(placement.EndsAt.Value.Date)))
        { TempData["Error"] = "Ngày nhật ký phải nằm trong thời gian thực tập và không ở tương lai."; return RedirectToAction(nameof(Placement)); }
        db.InternshipLogs.Add(new InternshipLog { Id = Guid.NewGuid(), PlacementId = placement.Id, WorkDate = input.WorkDate, WorkHours = input.WorkHours, WorkDescription = input.WorkDescription.Trim(), Outcome = input.Outcome.Trim(), Difficulty = input.Difficulty.Trim(), TechnologiesUsed = input.TechnologiesUsed.Trim(), EvidenceUrl = input.EvidenceUrl.Trim(), CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct); TempData["Status"] = "Đã ghi nhật ký thực tập."; return RedirectToAction(nameof(Placement));
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(21 * 1024 * 1024)]
    public async Task<IActionResult> UploadReport(InternshipReportInput input, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(x => x.Semester).Include(x => x.Student)
            .FirstOrDefaultAsync(x => x.Id == input.PlacementId && x.StudentId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null || !placement.Semester.IsActive || placement.Semester.IsArchived) return NotFound();
        var file = input.File;
        var extension = file is null ? "" : Path.GetExtension(file.FileName).ToLowerInvariant();
        if (file is null || file.Length is <= 0 or > 20 * 1024 * 1024
            || extension is not (".pdf" or ".doc" or ".docx")
            || !await UploadedFileValidator.HasExpectedContentAsync(file, ct))
        {
            TempData["Error"] = "Chọn tệp PDF hoặc Word đúng định dạng, dung lượng tối đa 20 MB.";
            return RedirectToAction(nameof(Placement));
        }
        if (input.SlideFile is not null && (input.Kind != InternshipReportKind.Final
            || !await IsValidSlideAsync(input.SlideFile, ct)))
        {
            TempData["Error"] = "Tệp trình bày chỉ đi kèm báo cáo cuối kỳ, định dạng PDF hoặc PowerPoint, tối đa 20 MB.";
            return RedirectToAction(nameof(Placement));
        }
        if (!Enum.IsDefined(input.Kind)) return BadRequest();
        var period = input.Kind switch
        {
            InternshipReportKind.Final => "Cuối kỳ",
            InternshipReportKind.CompanyEvaluation => "Đánh giá của công ty",
            _ => input.PeriodLabel.Trim()
        };
        if (string.IsNullOrWhiteSpace(period))
        {
            TempData["Error"] = "Nhập kỳ báo cáo, ví dụ: Tuần 1–4.";
            return RedirectToAction(nameof(Placement));
        }
        var dueAt = input.Kind is InternshipReportKind.Final or InternshipReportKind.CompanyEvaluation
            ? placement.Semester.InternshipFinalReportDueAt
            : placement.Semester.InternshipProgressReportDueAt;
        if (period.Length > 120) { TempData["Error"] = "Kỳ báo cáo tối đa 120 ký tự."; return RedirectToAction(nameof(Placement)); }
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var version = (await db.InternshipReports.Where(x => x.PlacementId == placement.Id && x.Kind == input.Kind && x.PeriodLabel == period).MaxAsync(x => (int?)x.VersionNumber, ct) ?? 0) + 1;
        var stored = $"{Guid.NewGuid():N}{extension}";
        var slideExtension = input.SlideFile is null ? "" : Path.GetExtension(input.SlideFile.FileName).ToLowerInvariant();
        var slideStored = input.SlideFile is null ? "" : $"{Guid.NewGuid():N}{slideExtension}";
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "internship-reports");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, stored);
        try
        {
            await using (var stream = System.IO.File.Create(path)) await file.CopyToAsync(stream, ct);
            if (input.SlideFile is not null)
            {
                await using var slideStream = System.IO.File.Create(Path.Combine(folder, slideStored));
                await input.SlideFile.CopyToAsync(slideStream, ct);
            }
            db.InternshipReports.Add(new InternshipReport
            {
                Id = Guid.NewGuid(), PlacementId = placement.Id, Kind = input.Kind, PeriodLabel = period,
                VersionNumber = version, OriginalFileName = Path.GetFileName(file.FileName), StoredFileName = stored,
                SlideOriginalFileName = input.SlideFile is null ? "" : Path.GetFileName(input.SlideFile.FileName),
                SlideStoredFileName = slideStored,
                SubmittedById = User.GetUserId(), SubmittedAt = DateTimeOffset.UtcNow, DueAt = dueAt,
                IsLate = dueAt.HasValue && DateTimeOffset.UtcNow > dueAt.Value
            });
            foreach (var recipientId in new[] { placement.FacultyAdvisorId, placement.CompanyMentorId }.Where(x => x.HasValue).Select(x => x!.Value).Distinct())
                db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = recipientId, SemesterId = placement.SemesterId, Title = "Báo cáo thực tập mới", Body = $"{placement.Student.FullName} đã nộp {period}, phiên bản {version}.", Link = recipientId == placement.FacultyAdvisorId ? "/Lecturer/Internships" : "/Enterprise/Opportunities", CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            var slidePath = Path.Combine(folder, slideStored);
            if (System.IO.File.Exists(slidePath)) System.IO.File.Delete(slidePath);
            throw;
        }
        TempData["Status"] = $"Đã nộp báo cáo {period}, phiên bản {version}{(dueAt.HasValue && DateTimeOffset.UtcNow > dueAt.Value ? " (nộp trễ)" : "")}.";
        return RedirectToAction(nameof(Placement));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewCompany(Guid placementId, decimal score, string comments, CancellationToken ct)
    {
        if (score < 0 || score > 10) return BadRequest();
        if (comments is { Length: > 2000 }) { TempData["Error"] = "Nhận xét tối đa 2.000 ký tự."; return RedirectToAction(nameof(Placement)); }
        var placement = await db.InternshipPlacements.Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.StudentId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null) return Forbid();
        if (!placement.Semester.IsActive || placement.Semester.IsArchived) { TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể cập nhật đánh giá."; return RedirectToAction(nameof(Placement)); }
        var evaluation = await db.InternshipEvaluations.FirstOrDefaultAsync(x => x.PlacementId == placementId && x.EvaluatorId == User.GetUserId() && x.Kind == InternshipEvaluatorKind.StudentCompanyReview, ct);
        if (evaluation is null) { evaluation = new InternshipEvaluation { Id = Guid.NewGuid(), PlacementId = placementId, EvaluatorId = User.GetUserId(), Kind = InternshipEvaluatorKind.StudentCompanyReview, EvaluatedAt = DateTimeOffset.UtcNow }; db.InternshipEvaluations.Add(evaluation); }
        evaluation.Score = score; evaluation.Comments = comments.Trim(); evaluation.EvaluatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct); TempData["Status"] = "Đã gửi đánh giá đơn vị thực tập."; return RedirectToAction(nameof(Placement));
    }

    [HttpGet]
    public async Task<IActionResult> IntroLetter(Guid placementId, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Include(x => x.Student)
            .Include(x => x.FacultyAdvisor)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.StudentId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null) return NotFound();
        return View(placement);
    }

    [HttpGet]
    public async Task<IActionResult> AcceptanceForm(Guid placementId, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Include(x => x.Student)
            .Include(x => x.FacultyAdvisor)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.StudentId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null) return NotFound();
        return View(placement);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> UploadAcceptanceLetter(Guid placementId, IFormFile? file, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == placementId && item.StudentId == User.GetUserId(), ct);
        if (placement is null) return NotFound();
        if (!placement.Semester.IsActive || placement.Semester.IsArchived)
        { TempData["Error"] = "Đợt đã đóng; không thể cập nhật giấy tiếp nhận."; return RedirectToAction(nameof(Index)); }
        if (file is null || !await IsValidAcceptanceLetterAsync(file, ct))
        { TempData["Error"] = "Chọn giấy tiếp nhận dạng PDF hoặc Word, tối đa 10 MB."; return RedirectToAction(nameof(Index)); }
        var saved = await StoreAcceptanceLetterAsync(file, ct);
        placement.AcceptanceLetterStoredFileName = saved.StoredName;
        placement.AcceptanceLetterOriginalFileName = saved.OriginalName;
        placement.AcceptanceLetterUploadedAt = DateTimeOffset.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            var savedPath = Path.Combine(environment.ContentRootPath, "App_Data", "internship-acceptance", saved.StoredName);
            if (System.IO.File.Exists(savedPath)) System.IO.File.Delete(savedPath);
            TempData["Error"] = "Không thể lưu giấy tiếp nhận thực tập. Vui lòng thử lại.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã cập nhật giấy tiếp nhận thực tập.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAcceptanceLetter(Guid placementId, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == placementId && item.StudentId == User.GetUserId(), ct);
        if (placement is null || string.IsNullOrWhiteSpace(placement.AcceptanceLetterStoredFileName)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "internship-acceptance", Path.GetFileName(placement.AcceptanceLetterStoredFileName));
        return System.IO.File.Exists(path) ? PhysicalFile(path, "application/octet-stream", placement.AcceptanceLetterOriginalFileName) : NotFound();
    }

    private static async Task<bool> IsValidAcceptanceLetterAsync(IFormFile file, CancellationToken ct)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        return file.Length is > 0 and <= 10 * 1024 * 1024 && (extension is ".pdf" or ".doc" or ".docx")
            && await UploadedFileValidator.HasExpectedContentAsync(file, ct);
    }

    private static async Task<bool> IsValidSlideAsync(IFormFile file, CancellationToken ct)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        return file.Length is > 0 and <= 20 * 1024 * 1024 && (extension is ".pdf" or ".pptx")
            && await UploadedFileValidator.HasExpectedContentAsync(file, ct);
    }

    private async Task<(string StoredName, string OriginalName)> StoreAcceptanceLetterAsync(IFormFile file, CancellationToken ct)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "internship-acceptance");
        Directory.CreateDirectory(folder);
        await using var stream = System.IO.File.Create(Path.Combine(folder, storedName));
        await file.CopyToAsync(stream, ct);
        return (storedName, Path.GetFileName(file.FileName));
    }
}
