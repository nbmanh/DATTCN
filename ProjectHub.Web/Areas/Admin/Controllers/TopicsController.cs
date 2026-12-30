using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;
using System.Data;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class TopicsController(AppDbContext db, IWebHostEnvironment environment, UserManager<AppUser> userManager) : Controller
{
    public async Task<IActionResult> Index(string? search, Guid? semesterId, string? academicYear, TopicStatus? status, Guid? lecturerId)
    {
        ViewData["Nav"] = "topics";
        ViewData["Title"] = "Duyệt đề tài";
        ViewData["Section"] = "Đề tài";
        var department = await CurrentDepartmentAsync();
        var semesters = await db.Semesters.AsNoTracking().Where(x => x.Kind == SemesterKind.Capstone && (department == null || x.Department == department))
            .OrderByDescending(x => x.AcademicYear).ThenByDescending(x => x.Name).ThenBy(x => x.CourseName).ThenBy(x => x.CohortName)
            .Select(x => new { x.Id, Label = x.AcademicYear + " · " + x.Name + " · " + x.CourseName + " · Khóa " + x.CohortName + " · " + x.Major })
            .ToListAsync();
        ViewBag.Semesters = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(semesters, "Id", "Label", semesterId);
        ViewBag.Search = search;
        ViewBag.AcademicYear = academicYear;
        ViewBag.Status = status;
        ViewBag.LecturerId = lecturerId;

        var lecturers = (await userManager.GetUsersInRoleAsync("Lecturer"))
            .Where(item => item.IsActive && (department == null || item.Department == department))
            .OrderBy(item => item.FullName, StringComparer.Ordinal)
            .ToList();
        ViewBag.Lecturers = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(lecturers, "Id", "FullName", lecturerId);

        var query = db.Topics.AsNoTracking()
            .Include(item => item.Lecturer)
            .Include(item => item.Semester)
            .Include(item => item.CourseClass)
            .Where(item => department == null || item.Semester.Department == department)
            .Where(item => !semesterId.HasValue || item.SemesterId == semesterId.Value)
            .Where(item => string.IsNullOrWhiteSpace(academicYear) || item.Semester.AcademicYear == academicYear.Trim())
            .Where(item => !status.HasValue || item.Status == status.Value)
            .Where(item => !lecturerId.HasValue || item.LecturerId == lecturerId.Value)
            .Where(item => string.IsNullOrWhiteSpace(search) || item.Title.Contains(search.Trim()) || item.Lecturer.FullName.Contains(search.Trim()) || item.Field.Contains(search.Trim()))
            .OrderBy(item => item.Status)
            .ThenBy(item => item.Title);
        var rows = await query.Select(item => new
        {
            item.Id,
            item.Title,
            LecturerName = item.Lecturer.FullName,
            item.LecturerId,
            SemesterName = item.Semester.AcademicYear + " · " + item.Semester.Name + " · " + item.Semester.Major,
            item.Semester.Department,
            item.Semester.IsActive,
            item.Semester.IsArchived,
            item.CurrentTeams,
            item.MaxTeams,
            item.Status,
            item.ReviewNote,
            HasReference = item.ReferenceStoredFileName != null,
            HasProposalDocument = item.ProposalStoredFileName != null,
            IsStudentProposed = item.ProposedByStudentId != null,
            CourseClassName = item.CourseClass == null ? "Chưa gán lớp" : (string.IsNullOrWhiteSpace(item.CourseClass.Code) ? item.CourseClass.Name : item.CourseClass.Code),
            HasTeams = db.Teams.Any(team => team.TopicId == item.Id),
            HasMatchingAssignments = db.MatchingAssignments.Any(assignment => assignment.TopicId == item.Id)
        }).ToListAsync();
        var items = rows.Select(item =>
        {
            var isSemesterWritable = item.IsActive && !item.IsArchived;
            var canAssign = item.IsStudentProposed && isSemesterWritable
                && item.Status is TopicStatus.Draft or TopicStatus.RevisionRequested
                && !item.HasTeams && !item.HasMatchingAssignments;
            var options = lecturers
                .Where(lecturer => string.IsNullOrWhiteSpace(item.Department) || lecturer.Department == item.Department)
                .Select(lecturer => new TopicSupervisorOption(lecturer.Id, lecturer.FullName))
                .ToList();
            return new TopicListItem(item.Id, item.Title, item.LecturerName, item.SemesterName,
                item.CurrentTeams, Math.Min(item.MaxTeams, 2), item.Status, item.ReviewNote, item.HasReference,
                item.LecturerId, item.IsStudentProposed, canAssign, options, isSemesterWritable, item.HasProposalDocument,
                CourseClassName: item.CourseClassName);
        }).ToList();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignSupervisor(Guid id, Guid lecturerId, CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var topic = await db.Topics.Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id && (department == null || item.Semester.Department == department), ct);
        if (topic is null) return NotFound();
        if (topic.ProposedByStudentId is null || !topic.Semester.IsActive || topic.Semester.IsArchived
            || topic.Status is not (TopicStatus.Draft or TopicStatus.RevisionRequested)
            || await db.Teams.AnyAsync(team => team.TopicId == topic.Id, ct)
            || await db.MatchingAssignments.AnyAsync(assignment => assignment.TopicId == topic.Id, ct))
        {
            TempData["Error"] = "Chỉ phân công giảng viên cho đề tài sinh viên đang chờ duyệt.";
            return RedirectToAction(nameof(Index));
        }

        var lecturer = await userManager.FindByIdAsync(lecturerId.ToString());
        if (lecturer is null || !lecturer.IsActive || !await userManager.IsInRoleAsync(lecturer, "Lecturer")
            || (department is not null && lecturer.Department != department)
            || (!string.IsNullOrWhiteSpace(topic.Semester.Department) && lecturer.Department != topic.Semester.Department))
        {
            TempData["Error"] = "Chọn giảng viên đang hoạt động trong đúng khoa của đề tài.";
            return RedirectToAction(nameof(Index));
        }
        if (topic.LecturerId == lecturer.Id)
        {
            TempData["Status"] = "Giảng viên này đang được phân công cho đề tài.";
            return RedirectToAction(nameof(Index));
        }

        var semesterCapacity = await db.SemesterLecturerCapacities.AsNoTracking()
            .Where(item => item.SemesterId == topic.SemesterId && item.LecturerId == lecturer.Id)
            .Select(item => (int?)item.AdvisorCapacity).FirstOrDefaultAsync(ct);
        var profileCapacity = await db.LecturerProfiles.AsNoTracking()
            .Where(item => item.UserId == lecturer.Id)
            .Select(item => (int?)item.SupervisorCapacity).FirstOrDefaultAsync(ct);
        var capacity = semesterCapacity ?? profileCapacity;
        var currentStudents = await db.Teams.AsNoTracking()
            .Where(team => team.SemesterId == topic.SemesterId && team.TopicId != null && team.Topic!.LecturerId == lecturer.Id)
            .SelectMany(team => team.Members.Select(member => member.StudentId))
            .Distinct().CountAsync(ct);
        if (capacity.HasValue && currentStudents >= capacity.Value)
        {
            TempData["Error"] = $"Giảng viên {lecturer.FullName} đã đủ hạn mức hướng dẫn trong đợt này.";
            return RedirectToAction(nameof(Index));
        }

        var previousLecturerId = topic.LecturerId;
        topic.LecturerId = lecturer.Id;
        var now = DateTimeOffset.UtcNow;
        var body = $"Bạn được phân công hướng dẫn đề tài: {topic.Title}.";
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = lecturer.Id, SemesterId = topic.SemesterId,
            Title = "Đề tài sinh viên đề xuất cần xem xét", Body = body,
            Link = "/Lecturer/Topics", CreatedAt = now
        });
        if (previousLecturerId != lecturer.Id)
        {
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = previousLecturerId, SemesterId = topic.SemesterId,
                Title = "Đề tài đã chuyển giảng viên hướng dẫn", Body = $"Đề tài “{topic.Title}” được chuyển cho {lecturer.FullName}.",
                Link = "/Lecturer/Topics", CreatedAt = now
            });
        }
        if (topic.ProposedByStudentId is Guid studentId)
        {
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = studentId, SemesterId = topic.SemesterId,
                Title = "Đã phân công giảng viên hướng dẫn", Body = $"Đề tài “{topic.Title}” được phân công cho {lecturer.FullName}.",
                Link = "/Student/Topics", CreatedAt = now
            });
        }
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Phân công giảng viên hướng dẫn đề tài",
            EntityType = "Topic", EntityId = topic.Id.ToString(),
            Details = $"Đợt={topic.Semester.Name}; giảng viên cũ={previousLecturerId}; giảng viên mới={lecturer.FullName}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Đã phân công {lecturer.FullName} hướng dẫn đề tài.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(Guid id, TopicStatus status, string? reviewNote, CancellationToken ct)
    {
        if (!Enum.IsDefined(status))
            return BadRequest();
        var department = await CurrentDepartmentAsync();
        var topic = await db.Topics.Include(x => x.Semester).FirstOrDefaultAsync(x => x.Id == id && (department == null || x.Semester.Department == department), ct);
        if (topic is null)
            return NotFound();
        if (!topic.Semester.IsActive || topic.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; không thể thay đổi trạng thái đề tài.";
            return RedirectToAction(nameof(Index));
        }
        if (topic.ProposedByStudentId.HasValue && status == TopicStatus.Open)
        {
            TempData["Error"] = "Đề tài do sinh viên đề xuất được duyệt và gán cho nhóm đề xuất, không mở đăng ký chung.";
            return RedirectToAction(nameof(Index));
        }

        var validTransition = topic.Status switch
        {
            TopicStatus.Draft => status is TopicStatus.Open or TopicStatus.RevisionRequested or TopicStatus.Rejected,
            TopicStatus.RevisionRequested => status is TopicStatus.Open or TopicStatus.Rejected,
            TopicStatus.Open => status == TopicStatus.Closed,
            TopicStatus.Closed => status == TopicStatus.Open,
            TopicStatus.Rejected => false,
            _ => false
        };
        if (!validTransition)
        {
            TempData["Error"] = "Trạng thái đề tài không thể chuyển theo thao tác này.";
            return RedirectToAction(nameof(Index));
        }

        if ((status is TopicStatus.RevisionRequested or TopicStatus.Rejected) && string.IsNullOrWhiteSpace(reviewNote))
        { TempData["Error"] = "Nhập lý do yêu cầu chỉnh sửa hoặc từ chối đề tài."; return RedirectToAction(nameof(Index)); }

        if (status == TopicStatus.Open)
        {
            var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == topic.SemesterId, ct);
            var now = DateTimeOffset.UtcNow;
            if (semester is null || !semester.IsActive || semester.IsArchived
                || now < semester.RegistrationOpensAt || now > semester.RegistrationClosesAt)
            {
                TempData["Error"] = "Chỉ mở đề tài trong thời gian đăng ký của đợt đang hoạt động.";
                return RedirectToAction(nameof(Index));
            }
            topic.CurrentTeams = await db.Teams.CountAsync(item => item.TopicId == topic.Id, ct);
            if (topic.CurrentTeams >= Math.Min(topic.MaxTeams, 2))
            {
                TempData["Error"] = "Đề tài đã đủ số nhóm nên không thể mở thêm lượt đăng ký.";
                return RedirectToAction(nameof(Index));
            }
        }

        topic.Status = status;
        topic.ReviewNote = status is TopicStatus.RevisionRequested or TopicStatus.Rejected ? reviewNote!.Trim() : "";
        if (topic.ProposedByStudentId is Guid studentId)
        {
            var (title, body) = status switch
            {
                TopicStatus.Open => ("Đề tài đã được duyệt", $"Đề tài “{topic.Title}” đã được duyệt và mở đăng ký."),
                TopicStatus.RevisionRequested => ("Đề tài cần chỉnh sửa", $"Đề tài “{topic.Title}” cần chỉnh sửa: {topic.ReviewNote}"),
                TopicStatus.Rejected => ("Đề tài chưa được duyệt", $"Đề tài “{topic.Title}” chưa được duyệt: {topic.ReviewNote}"),
                TopicStatus.Closed => ("Đề tài đã đóng", $"Đề tài “{topic.Title}” đã đóng đăng ký."),
                _ => ("Đề tài được cập nhật", $"Trạng thái đề tài “{topic.Title}” đã thay đổi.")
            };
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = studentId, SemesterId = topic.SemesterId,
                Title = title, Body = body, Link = "/Student/Topics", CreatedAt = DateTimeOffset.UtcNow
            });
        }
        await db.SaveChangesAsync(ct);
        TempData["Status"] = status == TopicStatus.Open ? "Đã mở đăng ký đề tài." : status == TopicStatus.Rejected ? "Đã từ chối đề tài." : "Đã cập nhật trạng thái đề tài.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> DownloadReference(Guid id, CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync();
        var topic = await db.Topics.AsNoTracking().Include(x => x.Semester).FirstOrDefaultAsync(x => x.Id == id && (department == null || x.Semester.Department == department), ct);
        if (topic?.ReferenceStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references", Path.GetFileName(topic.ReferenceStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", $"Tai-lieu-{topic.Id}{Path.GetExtension(path)}");
    }

    public async Task<IActionResult> DownloadProposal(Guid id, CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync();
        var topic = await db.Topics.AsNoTracking().Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id && item.ProposalStoredFileName != null
                && (department == null || item.Semester.Department == department), ct);
        if (topic?.ProposalStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-proposals", Path.GetFileName(topic.ProposalStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", topic.ProposalOriginalFileName ?? "De-xuat-de-tai.docx");
    }

    private async Task<string?> CurrentDepartmentAsync()
    {
        if (!User.IsInRole("DepartmentHead")) return null;
        var user = await userManager.GetUserAsync(User);
        return user?.Department.Trim() ?? "";
    }
}
