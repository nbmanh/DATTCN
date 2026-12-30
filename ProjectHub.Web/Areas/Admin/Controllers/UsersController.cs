using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Xml;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public sealed class UsersController(UserManager<AppUser> userManager, AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? group = null, string? q = null, string? status = null)
    {
        ViewData["Nav"] = "users";
        ViewData["Title"] = "Người dùng";
        ViewData["Section"] = "Người dùng";
        var users = await userManager.Users.AsNoTracking().OrderBy(item => item.FullName).ToListAsync();
        var roleRows = await (from userRole in db.UserRoles.AsNoTracking()
                              join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                              select new { userRole.UserId, role.Name }).ToListAsync();
        var rolesByUser = roleRows.GroupBy(item => item.UserId)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Name!).ToList());
        var items = users.Select(user => new UserListItem(user.Id, user.FullName, user.UserName ?? "", user.Email ?? "",
            rolesByUser.GetValueOrDefault(user.Id, []), user.IsActive, user.StudentCode ?? user.StaffCode, user.Department)).ToList();
        var admins = items.Where(item => item.Roles.Any(role => role is "Admin" or "TrainingManager" or "DepartmentHead")).ToList();
        var lecturers = items.Where(item => item.Roles.Contains("Lecturer", StringComparer.Ordinal)).ToList();
        var students = items.Where(item => item.Roles.Contains("Student", StringComparer.Ordinal)).ToList();
        var enterprises = items.Where(item => item.Roles.Contains("EnterpriseMentor", StringComparer.Ordinal)).ToList();
        var search = q?.Trim();
        if (search?.Length > 100) search = search[..100];
        var requestedStatus = status?.Trim().ToLowerInvariant();
        var activeFilter = requestedStatus is "active" or "inactive" ? requestedStatus : "all";
        List<UserListItem> FilterUsers(IReadOnlyList<UserListItem> source) => source.Where(item =>
            (activeFilter == "all" || item.IsActive == (activeFilter == "active"))
            && (string.IsNullOrWhiteSpace(search)
                || item.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.UserName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.Email.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (item.Code?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false))).ToList();
        admins = FilterUsers(admins);
        lecturers = FilterUsers(lecturers);
        students = FilterUsers(students);
        enterprises = FilterUsers(enterprises);
        var requestedGroup = group?.Trim().ToLowerInvariant();
        var selectedGroup = requestedGroup is "lecturers" or "students" or "enterprises"
            ? requestedGroup
            : "admins";
        ViewBag.SelectedGroup = selectedGroup;
        ViewBag.CurrentSearch = search ?? "";
        ViewBag.CurrentStatus = activeFilter;
        return View(new UserDirectoryViewModel(admins, students, lecturers, enterprises));
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file, string initialPassword, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > 5 * 1024 * 1024
            || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
            || !await UploadedFileValidator.HasExpectedContentAsync(file, ct))
        {
            TempData["Error"] = "Chọn tệp .xlsx tối đa 5 MB với các cột HoTen, Email và MaSV hoặc MaCanBo.";
            return RedirectToAction(nameof(Index));
        }
        if (string.IsNullOrWhiteSpace(initialPassword) || initialPassword.Length is < 10 or > 100)
        {
            TempData["Error"] = "Mật khẩu ban đầu cần có từ 10 đến 100 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        IReadOnlyList<StudentGradeImportRow> rows;
        try { await using var stream = file.OpenReadStream(); rows = StudentGradeExcel.Read(stream); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or XmlException or FormatException or ArgumentException)
        { TempData["Error"] = $"File Excel không hợp lệ: {ex.Message}"; return RedirectToAction(nameof(Index)); }
        var created = 0;
        var errors = new List<string>();
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            var email = row.Email.Trim();
            var code = row.StudentCode.Trim();
            var staffCode = row.StaffCode.Trim();
            var roles = ParseImportedRoles(row.RoleText);
            if (string.IsNullOrWhiteSpace(row.FullName) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email) || roles is null)
            { errors.Add($"Dòng {row.RowNumber}: thiếu họ tên/email hợp lệ hoặc vai trò không được hỗ trợ."); continue; }
            var userName = roles.Contains("Student") ? code : staffCode;
            if (string.IsNullOrWhiteSpace(userName)) userName = email.Split('@')[0];
            if (roles.Contains("Student") && string.IsNullOrWhiteSpace(code))
            { errors.Add($"Dòng {row.RowNumber}: tài khoản sinh viên cần MaSV."); continue; }
            if (roles.Contains("Lecturer") && string.IsNullOrWhiteSpace(staffCode)) staffCode = userName;
            if (await userManager.FindByNameAsync(userName) is not null || await userManager.FindByEmailAsync(email) is not null)
            { errors.Add($"Dòng {row.RowNumber}: tên đăng nhập hoặc email đã tồn tại."); continue; }
            decimal? gpa = null;
            if (!string.IsNullOrWhiteSpace(row.GpaText))
            {
                if (!TryParseGpa(row.GpaText, out var parsedGpa) || parsedGpa is < 0 or > 4) { errors.Add($"Dòng {row.RowNumber}: GPA phải nằm trong khoảng 0–4."); continue; }
                gpa = parsedGpa;
            }
            int? credits = null;
            if (!string.IsNullOrWhiteSpace(row.CreditsText))
            {
                if (!int.TryParse(row.CreditsText, out var parsedCredits) || parsedCredits is < 0 or > 500) { errors.Add($"Dòng {row.RowNumber}: số tín chỉ phải nằm trong khoảng 0–500."); continue; }
                credits = parsedCredits;
            }
            AcademicCatalogEntry? academicClass = null;
            if (roles.Contains("Student") && !string.IsNullOrWhiteSpace(row.ClassName))
            {
                var classMatches = await db.AcademicCatalogEntries.AsNoTracking()
                    .Include(entry => entry.Parent).ThenInclude(entry => entry!.Parent).ThenInclude(entry => entry!.Parent)
                    .Where(entry => entry.Kind == AcademicCatalogKind.AdministrativeClass && entry.IsActive
                        && (entry.Name == row.ClassName.Trim() || entry.Code == row.ClassName.Trim())).ToListAsync(ct);
                var matchingClasses = classMatches.Where(entry => entry.Parent?.Kind == AcademicCatalogKind.Cohort
                    && entry.Parent.Parent?.Kind == AcademicCatalogKind.Major
                    && entry.Parent.Parent.Parent?.Kind == AcademicCatalogKind.Department
                    && (string.IsNullOrWhiteSpace(row.Department) || string.Equals(row.Department.Trim(), entry.Parent.Parent.Parent.Name, StringComparison.OrdinalIgnoreCase))
                    && (string.IsNullOrWhiteSpace(row.Major) || string.Equals(row.Major.Trim(), entry.Parent.Parent.Name, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (matchingClasses.Count != 1)
                { errors.Add($"Dòng {row.RowNumber}: lớp {row.ClassName} chưa có trong danh mục khoa/ngành/khóa/lớp."); continue; }
                academicClass = matchingClasses[0];
            }
            var department = academicClass?.Parent?.Parent?.Parent?.Name ?? row.Department.Trim();
            var user = new AppUser { Id = Guid.NewGuid(), FullName = row.FullName.Trim(), UserName = userName, Email = email, Department = department, EmailConfirmed = false, IsActive = true };
            EnsureRoleProfiles(user, roles);
            if (roles.Contains("Student"))
            {
                user.StudentCode = code;
                user.Major = academicClass?.Parent?.Parent?.Name ?? row.Major.Trim();
                user.EnsureStudentProfile().AcademicClassId = academicClass?.Id;
                user.GPA = gpa; user.CompletedCredits = credits; user.Skills = row.Skills.Trim();
            }
            if (roles.Contains("Lecturer"))
            {
                user.StaffCode = string.IsNullOrWhiteSpace(staffCode) ? null : staffCode;
                user.ResearchAreas = row.ResearchAreas.Trim();
            }
            var result = await userManager.CreateAsync(user, initialPassword);
            if (result.Succeeded)
            {
                var roleResult = await userManager.AddToRolesAsync(user, roles);
                if (roleResult.Succeeded)
                {
                    created++;
                    db.AddAuditLog(this, "Nhập tài khoản từ Excel", "User", user.Id.ToString(),
                        $"Tên đăng nhập={user.UserName}; vai trò={string.Join(",", roles)}");
                }
                else { await userManager.DeleteAsync(user); errors.Add($"Dòng {row.RowNumber}: không gán được vai trò."); }
            }
            else errors.Add($"Dòng {row.RowNumber}: {string.Join(", ", result.Errors.Select(x => x.Description))}");
        }
        if (created > 0) await db.SaveChangesAsync(ct);
        TempData["Status"] = $"Đã tạo {created} tài khoản.";
        if (errors.Count > 0) TempData["ImportErrors"] = string.Join(" | ", errors.Take(10)) + (errors.Count > 10 ? $" | Còn {errors.Count - 10} lỗi." : "");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ImportTemplate()
    {
        IReadOnlyList<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>
        {
            new[] { "HoTen", "Email", "MaSV", "MaCanBo", "VaiTro", "Khoa", "Nganh", "Lop", "GPA", "TinChiTichLuy", "KyNang", "HuongNghienCuu" },
            new[] { "Nguyen Van A", "student@example.edu.vn", "SV0001", "", "Student", "CNTT", "KTPM", "64K1-CNTT", "3.2", "90", "C#, SQL", "He thong thong minh" },
            new[] { "Tran Thi B", "lecturer@example.edu.vn", "", "GV0001", "Lecturer", "CNTT", "", "", "", "", "AI; du lieu", "" },
            new[] { "Le Van C", "admin@example.edu.vn", "", "", "Admin", "CNTT", "", "", "", "", "" },
            new[] { "Pham Thi D", "mentor@example.edu.vn", "", "", "EnterpriseMentor", "CNTT", "", "", "", "", "" },
            new[] { "Nguyen Van E", "student-lecturer@example.edu.vn", "SV0002", "GV0002", "Student; Lecturer", "CNTT", "KTPM", "64K1-CNTT", "3.4", "100", "C#, SQL", "Du lieu" }
        };
        var bytes = SimpleXlsxExporter.Create(("Tai khoan", rows));
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "mau-nhap-tai-khoan.xlsx");
    }

    private static List<string>? ParseImportedRoles(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return ["Student"];
        var roles = raw.Split([';', '|'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToList();
        return roles.Count > 0 && roles.All(IsSupportedRole) ? roles : null;
    }

    private static bool TryParseGpa(string value, out decimal result) =>
        StudentGradeExcel.TryParseDecimal(value, out result);

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["Nav"] = "users";
        ViewData["Title"] = "Thêm người dùng";
        ViewData["Section"] = "Người dùng";
        await PopulateAcademicClassesAsync(null);
        return View(new UserFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel model)
    {
        ViewData["Nav"] = "users";
        ViewData["Title"] = "Thêm người dùng";
        ViewData["Section"] = "Người dùng";
        var assignedRoles = SelectedRoles(model);
        await ApplyAcademicClassAsync(model, assignedRoles);
        if (assignedRoles.Count == 0 || assignedRoles.Any(role => !IsSupportedRole(role)))
            ModelState.AddModelError(nameof(model.Roles), "Chọn ít nhất một vai trò hợp lệ.");
        if (string.IsNullOrWhiteSpace(model.Password))
            ModelState.AddModelError(nameof(model.Password), "Vui lòng nhập mật khẩu ban đầu.");
        else if (model.Password.Length is < 10 or > 100)
            ModelState.AddModelError(nameof(model.Password), "Mật khẩu cần có từ 10 đến 100 ký tự.");
        if (!ModelState.IsValid)
        {
            await PopulateAcademicClassesAsync(model.AcademicClassId);
            return View(model);
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            FullName = model.FullName.Trim(),
            UserName = model.UserName.Trim(),
            Email = model.Email.Trim(),
            Department = model.Department.Trim(),
            EmailConfirmed = true,
            IsActive = model.IsActive
        };
        EnsureRoleProfiles(user, assignedRoles);
        SetRoleProfileFields(user, model, assignedRoles);
        if (user.StudentProfile is not null) user.StudentProfile.AcademicClassId = model.AcademicClassId;
        var result = await userManager.CreateAsync(user, model.Password!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            await PopulateAcademicClassesAsync(model.AcademicClassId);
            return View(model);
        }

        var roleResult = await userManager.AddToRolesAsync(user, assignedRoles);
        if (!roleResult.Succeeded)
        {
            foreach (var error in roleResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            await userManager.DeleteAsync(user);
            await PopulateAcademicClassesAsync(model.AcademicClassId);
            return View(model);
        }
        db.AddAuditLog(this, "Tạo tài khoản", "User", user.Id.ToString(),
            $"Tên đăng nhập={user.UserName}; vai trò={string.Join(",", assignedRoles)}; hoạt động={user.IsActive}");
        await db.SaveChangesAsync();
        TempData["Status"] = "Đã tạo tài khoản thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        ViewData["Nav"] = "users";
        ViewData["Title"] = "Sửa người dùng";
        ViewData["Section"] = "Người dùng";
        var user = await db.Users.Include(item => item.StudentProfile).Include(item => item.LecturerProfile)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (user is null)
            return NotFound();
        var roles = await userManager.GetRolesAsync(user);
        await PopulateAcademicClassesAsync(user.StudentProfile?.AcademicClassId);
        return View(new UserFormViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            UserName = user.UserName ?? "",
            Email = user.Email ?? "",
            StudentCode = user.StudentCode,
            StaffCode = user.StaffCode,
            Department = user.Department, Major = user.Major, GPA = user.GPA, CompletedCredits = user.CompletedCredits,
            AcademicClassId = user.StudentProfile?.AcademicClassId,
            Roles = roles.ToList(),
            IsActive = user.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, UserFormViewModel model)
    {
        ViewData["Nav"] = "users";
        ViewData["Title"] = "Sửa người dùng";
        ViewData["Section"] = "Người dùng";
        var assignedRoles = SelectedRoles(model);
        await ApplyAcademicClassAsync(model, assignedRoles);
        if (assignedRoles.Count == 0 || assignedRoles.Any(role => !IsSupportedRole(role)))
            ModelState.AddModelError(nameof(model.Roles), "Chọn ít nhất một vai trò hợp lệ.");
        if (!ModelState.IsValid)
        {
            await PopulateAcademicClassesAsync(model.AcademicClassId);
            return View(model);
        }

        if (!string.IsNullOrEmpty(model.Password) && model.Password.Length is < 10 or > 100)
        {
            ModelState.AddModelError(nameof(model.Password), "Mật khẩu cần có từ 10 đến 100 ký tự.");
            await PopulateAcademicClassesAsync(model.AcademicClassId);
            return View(model);
        }

        var user = await db.Users.Include(item => item.StudentProfile).Include(item => item.LecturerProfile)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (user is null)
            return NotFound();

        var previousRoles = await userManager.GetRolesAsync(user);
        var previousActiveState = user.IsActive;
        user.FullName = model.FullName.Trim();
        user.Email = model.Email.Trim();
        user.Department = model.Department.Trim();
        EnsureRoleProfiles(user, assignedRoles);
        SetRoleProfileFields(user, model, assignedRoles);
        if (user.StudentProfile is not null) user.StudentProfile.AcademicClassId = model.AcademicClassId;
        user.IsActive = model.IsActive;
        var update = await userManager.UpdateAsync(user);
        if (!update.Succeeded)
        {
            foreach (var error in update.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            await PopulateAcademicClassesAsync(model.AcademicClassId);
            return View(model);
        }
        await userManager.UpdateSecurityStampAsync(user);

        var currentRoles = await userManager.GetRolesAsync(user);
        var rolesToRemove = currentRoles.Except(assignedRoles).ToArray();
        if (rolesToRemove.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, rolesToRemove);
            if (!removeResult.Succeeded)
            {
                foreach (var error in removeResult.Errors) ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }
        }
        var rolesToAdd = assignedRoles.Except(currentRoles).ToArray();
        if (rolesToAdd.Length > 0)
        {
            var addResult = await userManager.AddToRolesAsync(user, rolesToAdd);
            if (!addResult.Succeeded)
            {
                foreach (var error in addResult.Errors) ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }
        }

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var reset = await userManager.ResetPasswordAsync(user, token, model.Password);
            if (!reset.Succeeded)
            {
                foreach (var error in reset.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                await PopulateAcademicClassesAsync(model.AcademicClassId);
                return View(model);
            }
        }

        var roleChanges = previousRoles.Except(assignedRoles).Select(role => $"gỡ {role}")
            .Concat(assignedRoles.Except(previousRoles).Select(role => $"thêm {role}"));
        db.AddAuditLog(this, "Cập nhật tài khoản", "User", user.Id.ToString(),
            $"Tên đăng nhập={user.UserName}; vai trò={(roleChanges.Any() ? string.Join(",", roleChanges) : "không đổi")}; trạng thái={(previousActiveState == user.IsActive ? "không đổi" : user.IsActive ? "đã mở" : "đã khóa")}; đổi mật khẩu={!string.IsNullOrWhiteSpace(model.Password)}");
        await db.SaveChangesAsync();

        TempData["Status"] = "Đã cập nhật tài khoản.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ApplyAcademicClassAsync(UserFormViewModel model, IReadOnlyCollection<string> roles)
    {
        if (!roles.Contains("Student") || model.AcademicClassId is not Guid classId) return;
        var academicClass = await db.AcademicCatalogEntries.AsNoTracking()
            .Include(item => item.Parent).ThenInclude(item => item!.Parent).ThenInclude(item => item!.Parent)
            .FirstOrDefaultAsync(item => item.Id == classId && item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive);
        var cohort = academicClass?.Parent;
        var major = cohort?.Parent;
        var department = major?.Parent;
        if (cohort?.Kind != AcademicCatalogKind.Cohort || major?.Kind != AcademicCatalogKind.Major
            || department?.Kind != AcademicCatalogKind.Department || !cohort.IsActive || !major.IsActive || !department.IsActive)
        {
            ModelState.AddModelError(nameof(model.AcademicClassId), "Lớp phải thuộc khóa, ngành và khoa đang sử dụng.");
            return;
        }
        model.Department = department.Name;
        model.Major = major.Name;
        ModelState.Remove(nameof(model.Department));
        ModelState.Remove(nameof(model.Major));
    }

    private async Task PopulateAcademicClassesAsync(Guid? selectedId)
    {
        var items = await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive)
            .Include(item => item.Parent).ThenInclude(item => item!.Parent).ThenInclude(item => item!.Parent)
            .ToListAsync();
        var options = items.Where(item => item.Parent?.Kind == AcademicCatalogKind.Cohort
                && item.Parent.Parent?.Kind == AcademicCatalogKind.Major
                && item.Parent.Parent.Parent?.Kind == AcademicCatalogKind.Department)
            .OrderBy(item => item.Parent!.Parent!.Parent!.Name).ThenBy(item => item.Parent!.Parent!.Name)
            .ThenBy(item => item.Parent!.Name).ThenBy(item => item.Name)
            .Select(item => new SelectListItem(
                $"{item.Parent!.Parent!.Parent!.Name} · {item.Parent!.Parent!.Name} · {item.Parent!.Name} · {item.Name}",
                item.Id.ToString(), item.Id == selectedId))
            .ToList();
        ViewBag.AcademicClasses = options;
    }

    private static bool IsSupportedRole(string role) => role is "Admin" or "TrainingManager" or "DepartmentHead" or "Lecturer" or "Student" or "EnterpriseMentor";
    private static List<string> SelectedRoles(UserFormViewModel model) => model.Roles.Distinct(StringComparer.Ordinal).ToList();

    private static void EnsureRoleProfiles(AppUser user, IEnumerable<string> roles)
    {
        if (roles.Contains("Student", StringComparer.Ordinal)) user.EnsureStudentProfile();
        if (roles.Contains("Lecturer", StringComparer.Ordinal)) user.EnsureLecturerProfile();
    }

    private static void SetRoleProfileFields(AppUser user, UserFormViewModel model, IReadOnlyCollection<string> roles)
    {
        if (roles.Contains("Student"))
        {
            user.StudentCode = string.IsNullOrWhiteSpace(model.StudentCode) ? null : model.StudentCode.Trim();
            user.Major = model.Major.Trim(); user.GPA = model.GPA; user.CompletedCredits = model.CompletedCredits;
        }
        if (roles.Contains("Lecturer"))
            user.StaffCode = string.IsNullOrWhiteSpace(model.StaffCode) ? null : model.StaffCode.Trim();
    }
}
