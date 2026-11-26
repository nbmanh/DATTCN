using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class SemestersController(AppDbContext db, UserManager<AppUser> userManager) : Controller
{
    public async Task<IActionResult> Index(string? academicYear, Guid? periodId, Guid? departmentId, Guid? majorId,
        Guid? cohortId, Guid? courseId, CancellationToken cancellationToken)
    {
        SetPage();
        var department = await CurrentDepartmentAsync(cancellationToken);
        if (User.IsInRole("DepartmentHead") && string.IsNullOrWhiteSpace(department))
            return Forbid();
        var catalog = await db.AcademicCatalogEntries.AsNoTracking().Where(item => item.IsActive).ToListAsync(cancellationToken);
        var departments = catalog.Where(item => item.Kind == AcademicCatalogKind.Department).OrderBy(item => item.Name).ToList();
        var majors = catalog.Where(item => item.Kind == AcademicCatalogKind.Major).OrderBy(item => item.Name).ToList();
        var cohorts = catalog.Where(item => item.Kind == AcademicCatalogKind.Cohort).OrderBy(item => item.Name).ToList();
        var courses = catalog.Where(item => item.Kind == AcademicCatalogKind.Course).OrderBy(item => item.Name).ToList();
        if (department is not null)
        {
            var departmentEntry = departments.FirstOrDefault(item => item.Name == department);
            departmentId = departmentEntry?.Id;
        }

        IQueryable<Semester> query = db.Semesters.AsNoTracking().Include(item => item.Lecturer)
            .Where(item => department == null || item.Department == department);
        if (!string.IsNullOrWhiteSpace(academicYear)) query = query.Where(item => item.AcademicYear == academicYear);
        if (periodId.HasValue) query = query.Where(item => item.AcademicPeriodId == periodId);
        if (cohortId.HasValue) query = query.Where(item => item.AcademicCohortId == cohortId);
        if (courseId.HasValue) query = query.Where(item => item.AcademicCourseId == courseId);
        if (majorId.HasValue) query = query.Where(item => item.AcademicCohort != null && item.AcademicCohort.ParentId == majorId);
        if (departmentId.HasValue) query = query.Where(item => item.AcademicCohort != null
            && item.AcademicCohort.Parent != null && item.AcademicCohort.Parent.ParentId == departmentId);
        var items = await query
            .OrderByDescending(item => item.IsActive).ThenBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .ToListAsync(cancellationToken);
        ViewBag.AcademicYear = academicYear;
        ViewBag.PeriodId = periodId;
        ViewBag.DepartmentId = departmentId;
        ViewBag.MajorId = majorId;
        ViewBag.CohortId = cohortId;
        ViewBag.CourseId = courseId;
        ViewBag.AcademicYears = await db.Semesters.AsNoTracking().Select(item => item.AcademicYear).Distinct()
            .OrderByDescending(item => item).ToListAsync(cancellationToken);
        ViewBag.Periods = await db.AcademicPeriods.AsNoTracking()
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name).ToListAsync(cancellationToken);
        ViewBag.Departments = departments;
        ViewBag.Majors = majors;
        ViewBag.Cohorts = cohorts;
        ViewBag.Courses = courses;
        ViewBag.RosterCounts = await db.SemesterStudentRecords.AsNoTracking()
            .Where(record => items.Select(item => item.Id).Contains(record.SemesterId))
            .GroupBy(record => record.SemesterId)
            .ToDictionaryAsync(group => group.Key, group => group.Count(), cancellationToken);
        ViewBag.DeletedItems = await db.Semesters.IgnoreQueryFilters().AsNoTracking().Include(item => item.Lecturer)
            .Where(item => item.IsDeleted && (department == null || item.Department == department))
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name).ToListAsync(cancellationToken);
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Capacities(Guid id, CancellationToken ct)
    {
        SetPage();
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, ct);
        if (semester is null || !await CanManageAsync(semester, ct)) return NotFound();

        var department = await CurrentDepartmentAsync(ct);
        var lecturers = (await userManager.GetUsersInRoleAsync("Lecturer"))
            .Where(item => item.IsActive && (department is null || item.Department == department))
            .OrderBy(item => item.FullName).ToList();
        var overrides = await db.SemesterLecturerCapacities.AsNoTracking()
            .Where(item => item.SemesterId == id)
            .ToDictionaryAsync(item => item.LecturerId, item => item.AdvisorCapacity, ct);
        var loads = new Dictionary<Guid, int>();
        if (semester.Kind == SemesterKind.Capstone)
        {
            var capstoneLoads = await (from member in db.TeamMembers.AsNoTracking()
                                       join team in db.Teams.AsNoTracking() on member.TeamId equals team.Id
                                       join topic in db.Topics.AsNoTracking() on team.TopicId equals topic.Id
                                       where team.SemesterId == id
                                       group member by topic.LecturerId into membersGroup
                                       select new { LecturerId = membersGroup.Key, Count = membersGroup.Select(item => item.StudentId).Distinct().Count() })
                .ToListAsync(ct);
            loads = capstoneLoads.ToDictionary(item => item.LecturerId, item => item.Count);
        }
        else
        {
            var internshipLoads = await db.InternshipPlacements.AsNoTracking()
                .Where(item => item.SemesterId == id && item.IsApproved && item.FacultyAdvisorId.HasValue)
                .GroupBy(item => item.FacultyAdvisorId!.Value)
                .Select(group => new { LecturerId = group.Key, Count = group.Select(item => item.StudentId).Distinct().Count() })
                .ToListAsync(ct);
            loads = internshipLoads.ToDictionary(item => item.LecturerId, item => item.Count);
        }

        var rows = lecturers.Select(lecturer => new LecturerCapacityRow(
            lecturer.Id,
            lecturer.FullName,
            overrides.TryGetValue(lecturer.Id, out var semesterCapacity) ? semesterCapacity : null,
            lecturer.SupervisorCapacity,
            loads.GetValueOrDefault(lecturer.Id))).ToList();
        return View(new SemesterLecturerCapacityPage(id, semester.Name, semester.Kind, semester.IsArchived, rows));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCapacity(Guid semesterId, Guid lecturerId, int? capacity, CancellationToken ct)
    {
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId, ct);
        if (semester is null || semester.IsArchived || !await CanManageAsync(semester, ct)) return NotFound();
        if (capacity is < 0 or > 500)
        {
            TempData["Error"] = "Hạn mức phải từ 0 đến 500 sinh viên; để trống để dùng hạn mức mặc định.";
            return RedirectToAction(nameof(Capacities), new { id = semesterId });
        }

        var lecturer = await userManager.FindByIdAsync(lecturerId.ToString());
        var department = await CurrentDepartmentAsync(ct);
        if (lecturer is null || !lecturer.IsActive || (department is not null && lecturer.Department != department)
            || !await userManager.IsInRoleAsync(lecturer, "Lecturer")) return NotFound();

        var setting = await db.SemesterLecturerCapacities
            .FirstOrDefaultAsync(item => item.SemesterId == semesterId && item.LecturerId == lecturerId, ct);
        if (capacity is null)
        {
            if (setting is not null) db.SemesterLecturerCapacities.Remove(setting);
        }
        else if (setting is null)
        {
            db.SemesterLecturerCapacities.Add(new SemesterLecturerCapacity
            {
                SemesterId = semesterId,
                LecturerId = lecturerId,
                AdvisorCapacity = capacity.Value
            });
        }
        else setting.AdvisorCapacity = capacity.Value;

        db.AddAuditLog(this, "Cập nhật hạn mức hướng dẫn", "Semester", semesterId.ToString(),
            $"Giảng viên={lecturer.FullName}; hạn mức={(capacity?.ToString() ?? "mặc định")}");
        await db.SaveChangesAsync(ct);
        TempData["Status"] = capacity.HasValue
            ? $"Đã lưu hạn mức hướng dẫn của {lecturer.FullName} cho đợt {semester.Name}."
            : $"Đã dùng lại hạn mức mặc định cho {lecturer.FullName}.";
        return RedirectToAction(nameof(Capacities), new { id = semesterId });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        SetPage();
        var department = await CurrentDepartmentAsync(cancellationToken);
        if (User.IsInRole("DepartmentHead") && string.IsNullOrWhiteSpace(department))
            return Forbid();
        var model = new SemesterFormViewModel();
        if (department is not null) model.Department = department;
        await PopulateLecturersAsync();
        await PopulateCatalogsAsync(cancellationToken);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SemesterFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage();
        var department = await CurrentDepartmentAsync(cancellationToken);
        if (department is not null) model.Department = department;
        if (User.IsInRole("DepartmentHead") && string.IsNullOrWhiteSpace(department))
            return Forbid();
        await ApplyAcademicSelectionAsync(model, department, cancellationToken);
        ValidateSchedule(model);
        ValidateGradeWeights(model);
        if (!ModelState.IsValid)
        {
            await PopulateLecturersAsync();
            await PopulateCatalogsAsync(cancellationToken);
            return View(model);
        }

        var semester = new Semester
        {
            Id = Guid.NewGuid(),
            Name = model.Name.Trim(),
            AcademicYear = model.AcademicYear.Trim(),
            AcademicPeriodId = model.AcademicPeriodId,
            CourseName = model.CourseName.Trim(),
            AcademicCourseId = model.AcademicCourseId,
            CohortName = model.CohortName.Trim(),
            AcademicCohortId = model.AcademicCohortId,
            LecturerId = model.LecturerId,
            RegistrationOpensAt = new DateTimeOffset(model.RegistrationOpensAt),
            RegistrationClosesAt = new DateTimeOffset(model.RegistrationClosesAt),
            IsActive = model.IsActive,
            Kind = model.Kind,
            Department = model.Department.Trim(),
            Major = model.Major.Trim(),
            MinimumGpa = model.MinimumGpa,
            MinimumCredits = model.MinimumCredits,
            AdvisorGradeWeight = model.AdvisorGradeWeight,
            ReviewerGradeWeight = model.ReviewerGradeWeight,
            DefenseGradeWeight = model.DefenseGradeWeight,
            InternshipCompanyGradeWeight = model.InternshipCompanyGradeWeight,
            InternshipFacultyGradeWeight = model.InternshipFacultyGradeWeight,
            PassingScore = model.PassingScore,
            Prerequisites = model.Prerequisites.Trim(),
            InternshipProgressReportDueAt = model.InternshipProgressReportDueAt is DateTime progressDue ? new DateTimeOffset(progressDue) : null,
            InternshipFinalReportDueAt = model.InternshipFinalReportDueAt is DateTime finalDue ? new DateTimeOffset(finalDue) : null
        };
        db.Semesters.Add(semester);
        db.AddAuditLog(this, "Tạo đợt", "Semester", semester.Id.ToString(),
            $"Tên={semester.Name}; loại={semester.Kind}; năm học={semester.AcademicYear}; khóa={semester.CohortName}; môn={semester.CourseName}");
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = "Đã tạo đợt.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        SetPage();
        var item = await db.Semesters.FindAsync([id], cancellationToken);
        if (item is null || item.IsArchived || !await CanManageAsync(item, cancellationToken))
            return NotFound();
        await PopulateLecturersAsync();
        await PopulateCatalogsAsync(cancellationToken);
        return View(new SemesterFormViewModel
        {
            Id = item.Id,
            Name = item.Name,
            AcademicYear = item.AcademicYear,
            AcademicPeriodId = item.AcademicPeriodId,
            CourseName = item.CourseName,
            AcademicCourseId = item.AcademicCourseId,
            CohortName = item.CohortName,
            AcademicCohortId = item.AcademicCohortId,
            LecturerId = item.LecturerId,
            RegistrationOpensAt = item.RegistrationOpensAt.LocalDateTime,
            RegistrationClosesAt = item.RegistrationClosesAt.LocalDateTime,
            IsActive = item.IsActive,
            Kind = item.Kind,
            Department = item.Department,
            Major = item.Major,
            MinimumGpa = item.MinimumGpa,
            MinimumCredits = item.MinimumCredits,
            AdvisorGradeWeight = item.AdvisorGradeWeight,
            ReviewerGradeWeight = item.ReviewerGradeWeight,
            DefenseGradeWeight = item.DefenseGradeWeight,
            InternshipCompanyGradeWeight = item.InternshipCompanyGradeWeight,
            InternshipFacultyGradeWeight = item.InternshipFacultyGradeWeight,
            PassingScore = item.PassingScore,
            Prerequisites = item.Prerequisites,
            InternshipProgressReportDueAt = item.InternshipProgressReportDueAt?.LocalDateTime,
            InternshipFinalReportDueAt = item.InternshipFinalReportDueAt?.LocalDateTime
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, SemesterFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage();
        ValidateSchedule(model);
        ValidateGradeWeights(model);
        var item = await db.Semesters.FindAsync([id], cancellationToken);
        if (item is null || item.IsArchived || !await CanManageAsync(item, cancellationToken))
            return NotFound();
        var assignmentChanged = model.Kind != item.Kind || model.AcademicPeriodId != item.AcademicPeriodId
            || model.AcademicCourseId != item.AcademicCourseId || model.AcademicCohortId != item.AcademicCohortId;
        if (assignmentChanged && (await db.SemesterStudentRecords.AnyAsync(record => record.SemesterId == id, cancellationToken)
            || await db.Topics.AnyAsync(topic => topic.SemesterId == id, cancellationToken)
            || await db.Teams.AnyAsync(team => team.SemesterId == id, cancellationToken)
            || await db.InternshipPlacements.AnyAsync(placement => placement.SemesterId == id, cancellationToken)
            || await db.InternshipOpportunities.AnyAsync(opportunity => opportunity.SemesterId == id, cancellationToken)))
            ModelState.AddModelError(nameof(model.AcademicCourseId), "Kỳ, môn, khóa và loại đợt không thể đổi sau khi đã có sinh viên hoặc nghiệp vụ ghi nhận.");
        var department = await CurrentDepartmentAsync(cancellationToken);
        if (department is not null) model.Department = department;
        await ApplyAcademicSelectionAsync(model, department, cancellationToken);
        if (!ModelState.IsValid)
        {
            await PopulateLecturersAsync();
            await PopulateCatalogsAsync(cancellationToken);
            return View(model);
        }

        item.Name = model.Name.Trim();
        item.AcademicYear = model.AcademicYear.Trim();
        item.AcademicPeriodId = model.AcademicPeriodId;
        item.CourseName = model.CourseName.Trim();
        item.AcademicCourseId = model.AcademicCourseId;
        item.CohortName = model.CohortName.Trim();
        item.AcademicCohortId = model.AcademicCohortId;
        item.LecturerId = model.LecturerId;
        item.RegistrationOpensAt = new DateTimeOffset(model.RegistrationOpensAt);
        item.RegistrationClosesAt = new DateTimeOffset(model.RegistrationClosesAt);
        item.IsActive = model.IsActive;
        item.Kind = model.Kind; item.Department = model.Department.Trim(); item.Major = model.Major.Trim(); item.MinimumGpa = model.MinimumGpa; item.MinimumCredits = model.MinimumCredits;
        item.AdvisorGradeWeight = model.AdvisorGradeWeight; item.ReviewerGradeWeight = model.ReviewerGradeWeight; item.DefenseGradeWeight = model.DefenseGradeWeight;
        item.InternshipCompanyGradeWeight = model.InternshipCompanyGradeWeight; item.InternshipFacultyGradeWeight = model.InternshipFacultyGradeWeight;
        item.PassingScore = model.PassingScore;
        item.Prerequisites = model.Prerequisites.Trim();
        item.InternshipProgressReportDueAt = model.InternshipProgressReportDueAt is DateTime progressDue ? new DateTimeOffset(progressDue) : null;
        item.InternshipFinalReportDueAt = model.InternshipFinalReportDueAt is DateTime finalDue ? new DateTimeOffset(finalDue) : null;
        db.AddAuditLog(this, "Cập nhật đợt", "Semester", item.Id.ToString(),
            $"Tên={item.Name}; loại={item.Kind}; năm học={item.AcademicYear}; khoa={item.Department}; ngành={item.Major}; trạng thái={(item.IsActive ? "đang mở" : "đã đóng")}");
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = "Đã cập nhật đợt.";
        return RedirectToAction(nameof(Index));
    }

    private void ValidateSchedule(SemesterFormViewModel model)
    {
        if (model.RegistrationClosesAt <= model.RegistrationOpensAt)
            ModelState.AddModelError(nameof(model.RegistrationClosesAt), "Ngày đóng đăng ký phải sau ngày mở.");
    }

    private void ValidateGradeWeights(SemesterFormViewModel model)
    {
        var weights = new[] { model.AdvisorGradeWeight, model.ReviewerGradeWeight, model.DefenseGradeWeight };
        if (model.Kind == SemesterKind.Internship)
        {
            model.AdvisorGradeWeight = null;
            model.ReviewerGradeWeight = null;
            model.DefenseGradeWeight = null;
            var internshipWeights = new[] { model.InternshipCompanyGradeWeight, model.InternshipFacultyGradeWeight };
            if (internshipWeights.All(item => item is null)) return;
            if (internshipWeights.Any(item => item is null))
                ModelState.AddModelError(string.Empty, "Nhập đủ tỷ trọng doanh nghiệp và giảng viên hoặc để trống cả hai.");
            else if (internshipWeights.Sum(item => item!.Value) != 100m)
                ModelState.AddModelError(string.Empty, "Tổng tỷ trọng đánh giá doanh nghiệp và giảng viên phải bằng 100%.");
            return;
        }

        model.InternshipCompanyGradeWeight = null;
        model.InternshipFacultyGradeWeight = null;

        if (weights.All(item => item is null)) return;
        if (weights.Any(item => item is null))
            ModelState.AddModelError(string.Empty, "Nhập đủ ba tỷ trọng điểm hoặc để trống cả ba.");
        else if (weights.Sum(item => item!.Value) != 100m)
            ModelState.AddModelError(string.Empty, "Tổng tỷ trọng điểm hướng dẫn, phản biện và hội đồng phải bằng 100%.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(Guid id, CancellationToken ct)
    {
        var item = await db.Semesters.FindAsync([id], ct); if (item is null || !await CanManageAsync(item, ct)) return NotFound();
        item.IsArchived = !item.IsArchived; if (item.IsArchived) item.IsActive = false;
        db.AddAuditLog(this, item.IsArchived ? "Lưu trữ đợt" : "Mở lưu trữ đợt", "Semester", item.Id.ToString(),
            $"Tên={item.Name}; loại={item.Kind}");
        await db.SaveChangesAsync(ct); TempData["Status"] = item.IsArchived ? "Đã lưu trữ và khóa đợt." : "Đã mở lưu trữ."; return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SoftDelete(Guid id, CancellationToken ct)
    {
        var item = await db.Semesters.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (item is null || !item.IsArchived || !await CanManageAsync(item, ct)) return NotFound();
        item.IsDeleted = true;
        db.AddAuditLog(this, "Ẩn đợt khỏi danh sách", "Semester", item.Id.ToString(), $"Tên={item.Name}; dữ liệu được giữ nguyên.");
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã ẩn đợt khỏi danh sách. Dữ liệu vẫn được giữ và có thể khôi phục.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreDeleted(Guid id, CancellationToken ct)
    {
        var item = await db.Semesters.IgnoreQueryFilters().FirstOrDefaultAsync(row => row.Id == id && row.IsDeleted, ct);
        if (item is null || !await CanManageAsync(item, ct)) return NotFound();
        item.IsDeleted = false;
        db.AddAuditLog(this, "Khôi phục đợt đã ẩn", "Semester", item.Id.ToString(), $"Tên={item.Name}");
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã khôi phục đợt.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateLecturersAsync()
    {
        var lecturers = await userManager.GetUsersInRoleAsync("Lecturer");
        var department = await CurrentDepartmentAsync(CancellationToken.None);
        ViewBag.Lecturers = new SelectList(lecturers.Where(item => item.IsActive && (department is null || item.Department == department)).OrderBy(item => item.FullName), "Id", "FullName");
    }

    private async Task PopulateCatalogsAsync(CancellationToken ct)
    {
        ViewBag.AcademicPeriods = (await db.AcademicPeriods.AsNoTracking().Where(item => item.IsActive)
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name).ToListAsync(ct))
            .Select(item => new SelectListItem($"{item.Name} · {item.AcademicYear}", item.Id.ToString()));
        var entries = await db.AcademicCatalogEntries.AsNoTracking().Where(item => item.IsActive)
            .Include(item => item.Parent).ThenInclude(item => item!.Parent)
            .Include(item => item.Parent).ThenInclude(item => item!.Parent).ThenInclude(item => item!.Parent)
            .ToListAsync(ct);
        var cohorts = entries.Where(item => item.Kind == AcademicCatalogKind.Cohort)
            .Where(item => item.Parent?.Kind == AcademicCatalogKind.Major
                && item.Parent.Parent?.Kind == AcademicCatalogKind.Department)
            .OrderBy(item => item.Parent!.Parent!.Name).ThenBy(item => item.Parent!.Name).ThenBy(item => item.Name)
            .Select(item => new SelectListItem(
                $"{item.Parent!.Parent!.Name} · {item.Parent!.Name} · {item.Name}", item.Id.ToString()))
            .ToList();
        var department = User.IsInRole("DepartmentHead") ? await CurrentDepartmentAsync(ct) : null;
        if (department is not null) cohorts = cohorts.Where(item => item.Text.StartsWith(department + " · ", StringComparison.OrdinalIgnoreCase)).ToList();
        ViewBag.AcademicCohorts = cohorts;
        ViewBag.AcademicCourses = new SelectList(entries.Where(item => item.Kind == AcademicCatalogKind.Course)
            .OrderBy(item => item.Name), "Id", "Name");
    }

    private async Task ApplyAcademicSelectionAsync(SemesterFormViewModel model, string? department, CancellationToken ct)
    {
        var period = model.AcademicPeriodId is Guid periodId
            ? await db.AcademicPeriods.AsNoTracking().FirstOrDefaultAsync(item => item.Id == periodId && item.IsActive, ct)
            : null;
        if (period is null)
            ModelState.AddModelError(nameof(model.AcademicPeriodId), "Chọn kỳ học trong danh mục kỳ học.");
        else
        {
            model.AcademicYear = period.AcademicYear;
            model.Name = period.Name;
            ModelState.Remove(nameof(model.AcademicYear));
            ModelState.Remove(nameof(model.Name));
        }

        if (model.AcademicCohortId is not Guid cohortId)
        {
            ModelState.AddModelError(nameof(model.AcademicCohortId), "Chọn khóa tuyển sinh từ danh mục đã khai báo.");
            return;
        }
        var cohort = await db.AcademicCatalogEntries.AsNoTracking()
            .Include(item => item.Parent).ThenInclude(item => item!.Parent)
            .FirstOrDefaultAsync(item => item.Id == cohortId && item.IsActive, ct);
        var major = cohort?.Parent;
        var faculty = major?.Parent;
        if (cohort?.Kind != AcademicCatalogKind.Cohort || major?.Kind != AcademicCatalogKind.Major
            || faculty?.Kind != AcademicCatalogKind.Department || major.IsActive == false || faculty.IsActive == false)
        {
            ModelState.AddModelError(nameof(model.AcademicCohortId), "Khóa phải thuộc ngành và khoa đang sử dụng.");
            return;
        }
        if (department is not null && !string.Equals(department, faculty.Name, StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError(nameof(model.AcademicCohortId), "Khóa đã chọn không thuộc khoa được phân công cho bạn.");

        if (model.AcademicCourseId is not Guid courseId
            || !await db.AcademicCatalogEntries.AnyAsync(item => item.Id == courseId && item.Kind == AcademicCatalogKind.Course && item.IsActive, ct))
        {
            ModelState.AddModelError(nameof(model.AcademicCourseId), "Chọn học phần từ danh mục đã khai báo.");
            return;
        }

        model.Department = faculty.Name;
        model.Major = major.Name;
        model.CohortName = cohort.Name;
        model.CourseName = await db.AcademicCatalogEntries.Where(item => item.Id == courseId).Select(item => item.Name).FirstAsync(ct);
        ModelState.Remove(nameof(model.Department));
        ModelState.Remove(nameof(model.Major));
        ModelState.Remove(nameof(model.CohortName));
        ModelState.Remove(nameof(model.CourseName));
    }

    private async Task<string?> CurrentDepartmentAsync(CancellationToken ct)
    {
        if (!User.IsInRole("DepartmentHead")) return null;
        var user = await userManager.GetUserAsync(User);
        return user?.Department.Trim() ?? "";
    }

    private async Task<bool> CanManageAsync(Semester semester, CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync(ct);
        return department is null || (department.Length > 0 && string.Equals(semester.Department, department, StringComparison.OrdinalIgnoreCase));
    }

    private void SetPage()
    {
        ViewData["Nav"] = "semesters";
        ViewData["Title"] = "Đợt đồ án & Thực tập";
        ViewData["Section"] = "Đợt đồ án & Thực tập";
    }
}
