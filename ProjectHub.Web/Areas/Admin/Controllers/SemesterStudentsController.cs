using System.Data;
using System.Globalization;
using System.Xml;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class SemesterStudentsController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly UserManager<AppUser> users;

    public SemesterStudentsController(AppDbContext db, UserManager<AppUser> users) : base(users)
    { this.db = db; this.users = users; }

    [HttpGet]
    public async Task<IActionResult> Index(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == semesterId, ct);
        if (semester is null || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();
        ViewData["Nav"] = "semesters";
        ViewData["Title"] = "Danh sách sinh viên";
        ViewData["Section"] = "Đợt đồ án & Thực tập";
        var records = await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Include(item => item.Student).ThenInclude(student => student.StudentProfile).ThenInclude(profile => profile!.AcademicClass)
            .OrderBy(item => item.Student.StudentProfile!.StudentCode).ToListAsync(ct);
        var students = records.Select(item => new SemesterRosterRow(item.Student.StudentProfile?.StudentCode ?? "",
            item.Student.FullName, item.Student.StudentProfile?.Major ?? "", item.Student.StudentProfile?.AcademicClass?.Name ?? "", item.Student.StudentProfile?.GPA,
            item.Student.StudentProfile?.CompletedCredits)).ToList();
        return View(new SemesterRosterPage(semester.Id, semester.Name, semester.CourseName,
            semester.CohortName, semester.AcademicCohortId, semester.IsActive && !semester.IsArchived && !semester.IsDeleted, students));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncCohort(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId, ct);
        if (semester is null || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();
        if (!semester.IsActive || semester.IsArchived || semester.IsDeleted)
            return RedirectWithError(semesterId, "Đợt đã khóa; không thể cập nhật danh sách sinh viên.");
        if (semester.AcademicCohortId is not Guid cohortId)
            return RedirectWithError(semesterId, "Đợt chưa gắn với khóa tuyển sinh. Hãy cập nhật thông tin đợt trước.");

        var classIds = await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive && item.ParentId == cohortId)
            .Select(item => item.Id).ToListAsync(ct);
        if (classIds.Count == 0)
            return RedirectWithError(semesterId, "Khóa này chưa có lớp hành chính đang dùng trong danh mục.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var studentRoleId = await db.Roles.AsNoTracking().Where(item => item.Name == "Student")
            .Select(item => item.Id).FirstOrDefaultAsync(ct);
        if (studentRoleId == Guid.Empty)
            return RedirectWithError(semesterId, "Chưa cấu hình vai trò sinh viên trong hệ thống.");

        var cohortStudentIds = await (from user in db.Users
                                      join userRole in db.UserRoles on user.Id equals userRole.UserId
                                      where userRole.RoleId == studentRoleId && user.IsActive
                                          && user.StudentProfile != null
                                          && user.StudentProfile.AcademicClassId.HasValue
                                          && classIds.Contains(user.StudentProfile.AcademicClassId.Value)
                                      select user.Id).Distinct().ToListAsync(ct);
        var existingStudentIds = await db.SemesterStudentRecords.Where(item => item.SemesterId == semesterId)
            .Select(item => item.StudentId).ToHashSetAsync(ct);
        var newStudentIds = cohortStudentIds.Where(studentId => !existingStudentIds.Contains(studentId)).ToList();
        foreach (var studentId in newStudentIds)
            db.SemesterStudentRecords.Add(new SemesterStudentRecord
            {
                Id = Guid.NewGuid(), SemesterId = semesterId, StudentId = studentId,
                LecturerId = semester.LecturerId, UpdatedAt = DateTimeOffset.UtcNow
            });

        db.AddAuditLog(this, "Đồng bộ sinh viên từ các lớp thuộc khóa", "Semester", semesterId.ToString(),
            $"Khóa={semester.CohortName}; sinh viên trong lớp={cohortStudentIds.Count}; thêm mới={newStudentIds.Count}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = newStudentIds.Count == 0
            ? $"Danh sách đã đủ {cohortStudentIds.Count} sinh viên thuộc các lớp của khóa {semester.CohortName}."
            : $"Đã thêm {newStudentIds.Count} sinh viên từ các lớp của khóa {semester.CohortName}.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpGet]
    public async Task<IActionResult> Template(Guid semesterId, CancellationToken ct)
    {
        if (!await CanAccessSemesterAsync(db, semesterId, ct)
            || !await db.Semesters.AnyAsync(item => item.Id == semesterId, ct)) return NotFound();
        return File(StudentGradeExcel.CreateRosterTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "danh-sach-sinh-vien.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Export(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == semesterId, ct);
        if (semester is null || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();
        var records = await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Include(item => item.Student).ThenInclude(student => student.StudentProfile).ThenInclude(profile => profile!.AcademicClass)
            .OrderBy(item => item.Student.StudentProfile!.StudentCode).ToListAsync(ct);
        IReadOnlyList<IReadOnlyList<string>> rows = new IReadOnlyList<string>[]
        {
            new[] { "MaSV", "HoTen", "Khoa", "Nganh", "Lop", "GPA", "TinChi" }
        }.Concat(records.Select(item => (IReadOnlyList<string>)new[]
        {
            item.Student.StudentProfile?.StudentCode ?? "", item.Student.FullName, item.Student.Department,
            item.Student.StudentProfile?.Major ?? "", item.Student.StudentProfile?.AcademicClass?.Name ?? "",
            item.Student.StudentProfile?.GPA?.ToString("0.00", CultureInfo.InvariantCulture) ?? "",
            item.Student.StudentProfile?.CompletedCredits?.ToString(CultureInfo.InvariantCulture) ?? ""
        })).ToList();
        db.AddAuditLog(this, "Xuất danh sách sinh viên của đợt", "Semester", semesterId.ToString(),
            $"Số sinh viên={records.Count}");
        await db.SaveChangesAsync(ct);
        var safeName = string.Concat(semester.Name.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_')).Trim();
        return File(SimpleXlsxExporter.Create(("Danh sach SV", rows)),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"danh-sach-sinh-vien-{(safeName.Length == 0 ? semesterId.ToString("N") : safeName)}.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Import(Guid semesterId, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > 5 * 1024 * 1024
            || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
            || !await UploadedFileValidator.HasExpectedContentAsync(file, ct))
            return RedirectWithError(semesterId, "Chọn tệp Excel .xlsx tối đa 5 MB.");

        IReadOnlyList<StudentGradeImportRow> rows;
        try { await using var stream = file.OpenReadStream(); rows = StudentGradeExcel.Read(stream); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or XmlException or FormatException or ArgumentException)
        { return RedirectWithError(semesterId, $"File Excel không hợp lệ: {ex.Message}"); }
        if (rows.Count == 0) return RedirectWithError(semesterId, "File Excel chưa có sinh viên để nhập.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId, ct);
        if (semester is null || !semester.IsActive || semester.IsArchived || semester.IsDeleted
            || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();

        List<AcademicCatalogEntry> classOptions = [];
        if (semester.AcademicCohortId is Guid cohortId)
            classOptions = await db.AcademicCatalogEntries.AsNoTracking()
                .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive && item.ParentId == cohortId)
                .Include(item => item.Parent).ThenInclude(item => item!.Parent).ThenInclude(item => item!.Parent)
                .ToListAsync(ct);
        var classByName = new Dictionary<string, AcademicCatalogEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in classOptions)
        {
            classByName.TryAdd(entry.Name.Trim(), entry);
            if (!string.IsNullOrWhiteSpace(entry.Code)) classByName.TryAdd(entry.Code.Trim(), entry);
        }
        var allowedClassIds = classOptions.Select(item => item.Id).ToHashSet();

        var studentRole = await users.GetUsersInRoleAsync("Student");
        var studentIds = studentRole.Where(item => item.IsActive).Select(item => item.Id).ToHashSet();
        var codes = rows.Select(item => item.StudentCode.Trim()).Where(item => item.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var profiles = await db.StudentProfiles.Include(item => item.User)
            .Where(item => item.StudentCode != null && codes.Contains(item.StudentCode)).ToListAsync(ct);
        var byCode = profiles.Where(item => studentIds.Contains(item.UserId))
            .GroupBy(item => item.StudentCode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);
        var existing = await db.SemesterStudentRecords.Where(item => item.SemesterId == semesterId)
            .ToDictionaryAsync(item => item.StudentId, ct);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        var added = 0; var kept = 0; var updated = 0;

        foreach (var row in rows)
        {
            var code = row.StudentCode.Trim();
            if (code.Length == 0) { errors.Add($"Dòng {row.RowNumber}: thiếu mã sinh viên."); continue; }
            if (code.Length > 30 || row.FullName.Length > 150 || row.Department.Length > 150 || row.Major.Length > 150 || row.ClassName.Length > 150)
            { errors.Add($"Dòng {row.RowNumber}: mã, họ tên, khoa, ngành hoặc lớp vượt quá độ dài cho phép."); continue; }
            if (!seen.Add(code)) { errors.Add($"Dòng {row.RowNumber}: mã {code} bị lặp trong file."); continue; }
            if (!byCode.TryGetValue(code, out var matches) || matches.Count != 1)
            { errors.Add($"Dòng {row.RowNumber}: chưa có tài khoản sinh viên {code}; hãy nhập tài khoản trước."); continue; }
            decimal? gpa = null;
            if (!string.IsNullOrWhiteSpace(row.GpaText))
            {
                if (!StudentGradeExcel.TryParseDecimal(row.GpaText, out var value) || value is < 0 or > 4)
                { errors.Add($"Dòng {row.RowNumber}: GPA phải từ 0 đến 4."); continue; }
                gpa = value;
            }
            int? credits = null;
            if (!string.IsNullOrWhiteSpace(row.CreditsText))
            {
                if (!int.TryParse(row.CreditsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                    || value is < 0 or > 500) { errors.Add($"Dòng {row.RowNumber}: tín chỉ phải từ 0 đến 500."); continue; }
                credits = value;
            }

            var profile = matches[0];
            AcademicCatalogEntry? importedClass = null;
            if (!string.IsNullOrWhiteSpace(row.ClassName))
            {
                if (!semester.AcademicCohortId.HasValue || !classByName.TryGetValue(row.ClassName.Trim(), out importedClass))
                {
                    errors.Add($"Dòng {row.RowNumber}: lớp {row.ClassName} không thuộc khóa của đợt này.");
                    continue;
                }
            }
            if (profile.AcademicClassId.HasValue && !allowedClassIds.Contains(profile.AcademicClassId.Value)
                && semester.AcademicCohortId.HasValue)
            { errors.Add($"Dòng {row.RowNumber}: sinh viên {code} thuộc lớp hành chính khác với khóa của đợt này."); continue; }
            if (semester.AcademicCohortId.HasValue && !profile.AcademicClassId.HasValue && importedClass is null)
            { errors.Add($"Dòng {row.RowNumber}: sinh viên {code} chưa được gán lớp thuộc khóa của đợt này."); continue; }
            if (importedClass is not null && profile.AcademicClassId.HasValue && profile.AcademicClassId != importedClass.Id)
            { errors.Add($"Dòng {row.RowNumber}: lớp trong file không khớp hồ sơ sinh viên {code}."); continue; }
            if (!string.IsNullOrWhiteSpace(row.FullName)) profile.User.FullName = row.FullName.Trim();
            if (importedClass is not null)
            {
                profile.User.Department = importedClass.Parent?.Parent?.Parent?.Name ?? semester.Department;
                profile.Major = importedClass.Parent?.Parent?.Name ?? semester.Major;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(row.Department)) profile.User.Department = row.Department.Trim();
                else if (string.IsNullOrWhiteSpace(profile.User.Department)) profile.User.Department = semester.Department;
                if (!string.IsNullOrWhiteSpace(row.Major)) profile.Major = row.Major.Trim();
                else if (string.IsNullOrWhiteSpace(profile.Major)) profile.Major = semester.Major;
            }
            if (gpa.HasValue) profile.GPA = gpa;
            if (credits.HasValue) profile.CompletedCredits = credits;
            if (importedClass is not null) profile.AcademicClassId = importedClass.Id;

            if (existing.ContainsKey(profile.UserId)) { kept++; updated++; continue; }
            db.SemesterStudentRecords.Add(new SemesterStudentRecord
            {
                Id = Guid.NewGuid(), SemesterId = semesterId, StudentId = profile.UserId,
                LecturerId = semester.LecturerId, UpdatedAt = DateTimeOffset.UtcNow
            });
            added++;
        }

        if (added + updated > 0)
        {
            db.AddAuditLog(this, "Nhập danh sách sinh viên vào đợt", "Semester", semesterId.ToString(),
                $"Thêm={added}; cập nhật hồ sơ={updated}; giữ điểm và nhận xét hiện có.");
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        var message = $"Đã thêm {added} sinh viên vào đợt; {kept} sinh viên đã có trong danh sách. Hồ sơ GPA/tín chỉ được cập nhật khi có dữ liệu.";
        if (errors.Count > 0) message += " Lỗi: " + string.Join(" ", errors.Take(8));
        TempData[errors.Count > 0 ? "Error" : "Status"] = message;
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    private IActionResult RedirectWithError(Guid semesterId, string message)
    { TempData["Error"] = message; return RedirectToAction(nameof(Index), new { semesterId }); }

}
