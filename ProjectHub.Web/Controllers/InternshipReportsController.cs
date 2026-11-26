using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class InternshipReportsController(AppDbContext db, UserManager<AppUser> users, IWebHostEnvironment environment) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var report = await db.InternshipReports.Include(x => x.Placement).ThenInclude(x => x.Company)
            .Include(x => x.Placement).ThenInclude(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (report is null || !await CanViewAsync(report, ct)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "internship-reports", Path.GetFileName(report.StoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", report.OriginalFileName);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, string feedback, CancellationToken ct)
    {
        var report = await db.InternshipReports.Include(x => x.Placement).ThenInclude(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (report is null) return NotFound();
        if (!report.Placement.Semester.IsActive || report.Placement.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể sửa nhận xét báo cáo.";
            return RedirectToRoleHome();
        }
        var userId = User.GetUserId();
        var allowed = User.IsInRole("Lecturer") && report.Placement.FacultyAdvisorId == userId
            || User.IsInRole("EnterpriseMentor") && report.Placement.CompanyMentorId == userId;
        if (!allowed) return Forbid();
        if (string.IsNullOrWhiteSpace(feedback))
        {
            TempData["Error"] = "Nhập nhận xét trước khi gửi.";
            return RedirectToRoleHome();
        }
        report.Feedback = feedback.Trim();
        report.FeedbackById = userId;
        report.FeedbackAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã lưu nhận xét cho báo cáo thực tập.";
        return RedirectToRoleHome();
    }

    private async Task<bool> CanViewAsync(InternshipReport report, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager") || report.Placement.StudentId == userId
            || report.Placement.FacultyAdvisorId == userId || report.Placement.CompanyMentorId == userId)
            return true;
        if (!User.IsInRole("DepartmentHead")) return false;
        var user = await users.GetUserAsync(User);
        return !string.IsNullOrWhiteSpace(user?.Department)
            && string.Equals(user.Department.Trim(), report.Placement.Semester.Department, StringComparison.OrdinalIgnoreCase);
    }

    private IActionResult RedirectToRoleHome() => User.IsInRole("EnterpriseMentor")
        ? RedirectToAction("Index", "Opportunities", new { area = "Enterprise" })
        : RedirectToAction("Index", "Internships", new { area = "Lecturer" });
}
