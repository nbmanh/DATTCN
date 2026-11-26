using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class CompaniesController(AppDbContext db, UserManager<AppUser> users) : DepartmentScopedAdminController(users)
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        ViewData["Nav"] = "companies";
        ViewData["Title"] = "Đơn vị & Vị trí thực tập";
        ViewData["Section"] = "Đơn vị thực tập";
        ViewBag.Opportunities = await db.InternshipOpportunities
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Where(x => department == null || x.Semester.Department == department)
            .OrderByDescending(x => x.IsOpen)
            .ThenBy(x => x.Company.Name)
            .ToListAsync(ct);
        ViewBag.Placements = await db.InternshipPlacements
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Include(x => x.FacultyAdvisor)
            .Where(x => department == null || x.Semester.Department == department)
            .ToListAsync(ct);
        ViewBag.Semesters = await db.Semesters
            .Where(x => x.Kind == SemesterKind.Internship && x.IsActive && (department == null || x.Department == department))
            .OrderByDescending(x => x.AcademicYear)
            .ToListAsync(ct);
        var companies = db.Companies.AsNoTracking();
        if (department is not null)
            companies = companies.Where(company => db.InternshipOpportunities.Any(opportunity => opportunity.CompanyId == company.Id && opportunity.Semester.Department == department)
                || db.InternshipPlacements.Any(placement => placement.CompanyId == company.Id && placement.Semester.Department == department));
        return View(await companies.OrderByDescending(x => x.IsActive).ThenBy(x => x.Name).ToListAsync(ct));
    }

    [HttpGet]
    public IActionResult Create()
    {
        if (User.IsInRole("DepartmentHead") && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();
        ViewData["Nav"] = "companies";
        ViewData["Title"] = "Thêm đơn vị thực tập";
        ViewData["Section"] = "Đơn vị thực tập";
        return View(new Company { Name = "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Company input, CancellationToken ct)
    {
        if (User.IsInRole("DepartmentHead") && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            ModelState.AddModelError(nameof(input.Name), "Vui lòng nhập tên công ty/doanh nghiệp.");
            return View(input);
        }

        input.Id = Guid.NewGuid();
        input.Name = input.Name.Trim();
        input.Industry = input.Industry?.Trim() ?? "";
        input.Address = input.Address?.Trim() ?? "";
        input.ContactName = input.ContactName?.Trim() ?? "";
        input.ContactEmail = input.ContactEmail?.Trim() ?? "";
        input.ContactPhone = input.ContactPhone?.Trim() ?? "";
        input.AgreementReference = input.AgreementReference?.Trim() ?? "";
        input.IsApproved = true;
        input.IsActive = true;
        input.CreatedAt = DateTimeOffset.UtcNow;

        db.Companies.Add(input);
        await db.SaveChangesAsync(ct);
        TempData["Status"] = $"Đã thêm thành công doanh nghiệp đối tác: {input.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        if (User.IsInRole("DepartmentHead") && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();
        var company = await db.Companies.FindAsync([id], ct);
        if (company is null) return NotFound();
        ViewData["Nav"] = "companies";
        ViewData["Title"] = "Chỉnh sửa đơn vị thực tập";
        ViewData["Section"] = "Đơn vị thực tập";
        return View(company);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, Company input, CancellationToken ct)
    {
        if (User.IsInRole("DepartmentHead") && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();
        var company = await db.Companies.FindAsync([id], ct);
        if (company is null) return NotFound();

        if (string.IsNullOrWhiteSpace(input.Name))
        {
            ModelState.AddModelError(nameof(input.Name), "Tên doanh nghiệp không được để trống.");
            return View(input);
        }

        company.Name = input.Name.Trim();
        company.Industry = input.Industry?.Trim() ?? "";
        company.Address = input.Address?.Trim() ?? "";
        company.ContactName = input.ContactName?.Trim() ?? "";
        company.ContactEmail = input.ContactEmail?.Trim() ?? "";
        company.ContactPhone = input.ContactPhone?.Trim() ?? "";
        company.AgreementReference = input.AgreementReference?.Trim() ?? "";
        company.IsActive = input.IsActive;

        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã cập nhật thông tin doanh nghiệp.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> CreateOpportunity(Guid? companyId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        ViewData["Nav"] = "companies";
        ViewData["Title"] = "Đăng vị trí thực tập";
        ViewData["Section"] = "Đơn vị thực tập";
        var companies = await db.Companies.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var semesters = await ApplyDepartmentScope(db.Semesters.Where(x => x.Kind == SemesterKind.Internship
                && x.IsActive && !x.IsArchived && x.RegistrationOpensAt <= now && x.RegistrationClosesAt >= now), department)
            .OrderByDescending(x => x.AcademicYear).ToListAsync(ct);
        ViewBag.Companies = new SelectList(companies, "Id", "Name", companyId);
        ViewBag.Semesters = new SelectList(semesters, "Id", "Name");
        return View(new OpportunityFormViewModel { Capacity = 5, StartsAt = DateTimeOffset.UtcNow.Date, EndsAt = DateTimeOffset.UtcNow.Date.AddMonths(3) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOpportunity(Guid companyId, OpportunityFormViewModel input, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == input.SemesterId
            && item.Kind == SemesterKind.Internship && item.IsActive && !item.IsArchived
            && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now, ct);
        if (semester is null || !await CanAccessSemesterAsync(db, input.SemesterId, ct)) return NotFound();
        if (!await db.Companies.AnyAsync(item => item.Id == companyId && item.IsActive, ct))
        {
            TempData["Error"] = "Doanh nghiệp không tồn tại hoặc đã ngừng hoạt động.";
            return RedirectToAction(nameof(Index));
        }
        if (companyId == Guid.Empty || input.SemesterId == Guid.Empty || string.IsNullOrWhiteSpace(input.Title))
        {
            TempData["Error"] = "Vui lòng chọn doanh nghiệp, đợt thực tập và nhập tiêu đề vị trí.";
            return RedirectToAction(nameof(CreateOpportunity), new { companyId });
        }

        var opp = new InternshipOpportunity
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            SemesterId = input.SemesterId,
            Title = input.Title.Trim(),
            Description = input.Description?.Trim() ?? "",
            Requirements = input.Requirements?.Trim() ?? "",
            Location = input.Location?.Trim() ?? "",
            Benefits = input.Benefits?.Trim() ?? "",
            Capacity = Math.Max(1, input.Capacity),
            StartsAt = input.StartsAt,
            EndsAt = input.EndsAt,
            IsApproved = true,
            IsOpen = true
        };

        db.InternshipOpportunities.Add(opp);
        await db.SaveChangesAsync(ct);
        TempData["Status"] = $"Đã đăng vị trí thực tập mới: {opp.Title}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        if (User.IsInRole("DepartmentHead") && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();
        var company = await db.Companies.FindAsync([id], ct);
        if (company is null) return NotFound();
        company.IsApproved = true;
        company.IsActive = true;
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã duyệt đơn vị thực tập.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewOpportunity(Guid id, bool approve, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await db.InternshipOpportunities.Include(x => x.Company).Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item is null || !await CanAccessSemesterAsync(db, item.SemesterId, ct)) return NotFound();
        if (!item.Semester.IsActive || item.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; vị trí chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        item.IsApproved = approve;
        item.IsOpen = approve;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = approve ? "Đã duyệt và mở vị trí tuyển dụng." : "Đã từ chối vị trí tuyển dụng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleOpportunity(Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var item = await db.InternshipOpportunities.Include(x => x.Semester).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item is null || !await CanAccessSemesterAsync(db, item.SemesterId, ct)) return NotFound();
        if (!item.Semester.IsActive || item.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; vị trí chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        item.IsOpen = !item.IsOpen;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = item.IsOpen ? "Đã mở lại vị trí tuyển dụng." : "Đã đóng nhận hồ sơ vị trí này.";
        return RedirectToAction(nameof(Index));
    }
}
