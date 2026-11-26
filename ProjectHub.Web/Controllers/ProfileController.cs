using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class ProfileController(UserManager<AppUser> userManager, AppDbContext db, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "profile";
        ViewData["Title"] = "Hồ sơ cá nhân";
        ViewData["Section"] = "Hồ sơ cá nhân";

        var user = await LoadUserAsync(cancellationToken);

        if (user is null)
            return NotFound();

        var roleNames = await userManager.GetRolesAsync(user);
        var roleLabels = roleNames.Select(role => role switch
        {
            "Admin" => "Quản trị viên",
            "TrainingManager" => "Phòng đào tạo",
            "DepartmentHead" => "Trưởng bộ môn/Khoa",
            "Lecturer" => "Giảng viên",
            "Student" => "Sinh viên",
            "EnterpriseMentor" => "Doanh nghiệp",
            _ => null
        }).Where(label => label is not null);
        var role = string.Join(", ", roleLabels);

        return View(new AccountProfileViewModel { FullName = user.FullName, UserName = user.UserName ?? "", Email = user.Email, PhoneNumber = user.PhoneNumber, StudentCode = user.StudentCode, StaffCode = user.StaffCode, Role = role, IsActive = user.IsActive, Department = user.Department, Major = user.Major, GPA = user.GPA, Skills = user.Skills, Interests = user.Interests, ResearchAreas = user.ResearchAreas, Biography = user.Biography, SupervisorCapacity = user.SupervisorCapacity, HasCv = user.CvStoredFileName is not null });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(AccountProfileViewModel model, CancellationToken ct)
    {
        ModelState.Remove(nameof(model.CurrentPassword)); ModelState.Remove(nameof(model.NewPassword));
        ModelState.Remove(nameof(model.Department));
        ModelState.Remove(nameof(model.Major));
        ModelState.Remove(nameof(model.GPA));
        var user = await LoadUserAsync(ct); if (user is null) return NotFound();
        if (!ModelState.IsValid)
        {
            model.UserName = user.UserName ?? ""; model.Role = ""; model.IsActive = user.IsActive;
            model.Department = user.Department; model.Major = user.Major; model.GPA = user.GPA;
            model.SupervisorCapacity = user.SupervisorCapacity; model.HasCv = user.CvStoredFileName is not null;
            return View("Index", model);
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = model.PhoneNumber;
        user.Biography = model.Biography?.Trim() ?? "";
        if (await userManager.IsInRoleAsync(user, "Student"))
        {
            user.Skills = model.Skills?.Trim() ?? "";
            user.Interests = model.Interests?.Trim() ?? "";
        }
        if (await userManager.IsInRoleAsync(user, "Lecturer"))
        {
            user.ResearchAreas = model.ResearchAreas?.Trim() ?? "";
            user.SupervisorCapacity = model.SupervisorCapacity;
        }
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded) { TempData["Error"] = string.Join("; ", result.Errors.Select(x => x.Description)); return RedirectToAction(nameof(Index)); }
        TempData["Status"] = "Đã cập nhật hồ sơ."; return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(User.GetUserId().ToString()); if (user is null) return NotFound();
        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded) TempData["Error"] = string.Join("; ", result.Errors.Select(x => x.Description));
        else TempData["Status"] = "Đã đổi mật khẩu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> UploadCv(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > 10 * 1024 * 1024
            || Path.GetExtension(file.FileName).ToLowerInvariant() is not (".pdf" or ".doc" or ".docx")
            || !await UploadedFileValidator.HasExpectedContentAsync(file, ct))
        { TempData["Error"] = "CV phải đúng định dạng PDF/DOC/DOCX và tối đa 10 MB."; return RedirectToAction(nameof(Index)); }
        var user = await LoadUserAsync(ct); if (user is null) return NotFound();
        var dir = Path.Combine(environment.ContentRootPath, "App_Data", "cvs"); Directory.CreateDirectory(dir); var stored = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using (var stream = System.IO.File.Create(Path.Combine(dir, stored))) await file.CopyToAsync(stream, ct);
        user.CvStoredFileName = stored; await userManager.UpdateAsync(user); TempData["Status"] = "Đã lưu CV."; return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadCv(CancellationToken ct)
    {
        var user = await LoadUserAsync(ct); if (user?.CvStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "cvs", Path.GetFileName(user.CvStoredFileName)); if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", $"CV-{user.UserName}{Path.GetExtension(path)}");
    }

    private Task<AppUser?> LoadUserAsync(CancellationToken ct) => db.Users
        .Include(user => user.StudentProfile)
        .Include(user => user.LecturerProfile)
        .FirstOrDefaultAsync(user => user.Id == User.GetUserId(), ct);
}
