using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class PreferencesController(AppDbContext db, SemesterEligibilityService eligibilityService) : Controller
{
    public IActionResult Index(Guid? periodId, Guid? semesterId)
        => RedirectToAction("Index", "Topics", new { periodId, semesterId });

    private async Task<TopicPreferencePageViewModel> LoadPageAsync(Guid? periodId, Guid? semesterId, CancellationToken ct)
    {
        ViewData["Nav"] = "preferences"; ViewData["Title"] = "Nguyện vọng đề tài"; ViewData["Section"] = "Nguyện vọng đề tài";
        var semesters = await db.Semesters.AsNoTracking().Where(x => x.IsActive && !x.IsArchived && x.Kind == SemesterKind.Capstone
                && (!periodId.HasValue || x.AcademicPeriodId == periodId))
            .OrderByDescending(x => x.RegistrationClosesAt).ThenBy(x => x.CohortName).ThenBy(x => x.CourseName).ToListAsync(ct);
        var semester = semesters.FirstOrDefault(x => x.Id == semesterId) ?? semesters.FirstOrDefault();
        periodId ??= semester?.AcademicPeriodId;
        ViewBag.Periods = new SelectList(await db.AcademicPeriods.AsNoTracking().Where(period => period.IsActive
                && db.Semesters.Any(item => item.AcademicPeriodId == period.Id && item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived))
            .OrderByDescending(period => period.AcademicYear).ThenBy(period => period.Name)
            .Select(period => new { period.Id, Label = period.Name + " · " + period.AcademicYear }).ToListAsync(ct), "Id", "Label", periodId);
        ViewBag.Semesters = new SelectList(semesters.Select(x => new
        {
            x.Id,
            Label = $"{x.CourseName} · {x.CohortName}"
        }), "Id", "Label", semester?.Id);
        if (semester is null) return new TopicPreferencePageViewModel();
        var studentId = User.GetUserId();
        var eligible = await eligibilityService.IsEligibleAsync(studentId, semester, ct);
        var current = await db.TopicPreferences.Where(x => x.SemesterId == semester.Id && x.StudentId == studentId).ToDictionaryAsync(x => x.TopicId, x => x.Rank, ct);

        // Kiểm tra xem sinh viên có giảng viên hướng dẫn được phân công trong đợt này không
        var assignedAdvisor = await db.SemesterStudentRecords.AsNoTracking()
            .Include(x => x.Lecturer)
            .FirstOrDefaultAsync(x => x.SemesterId == semester.Id && x.StudentId == studentId && x.LecturerId != null, ct);

        var topicQuery = db.Topics.AsNoTracking().Include(x => x.Lecturer)
            .Where(x => x.SemesterId == semester.Id && x.Status == TopicStatus.Open);

        if (assignedAdvisor?.LecturerId is not null)
        {
            ViewBag.AssignedAdvisorName = assignedAdvisor.Lecturer?.FullName;
            topicQuery = topicQuery.Where(x => x.LecturerId == assignedAdvisor.LecturerId.Value);
        }

        var topicRecords = await topicQuery.OrderBy(x => x.Title).ToListAsync(ct);
        var topics = topicRecords.Select(topic =>
            new PreferenceTopicViewModel(topic.Id, topic.Title, topic.Lecturer.FullName, topic.Field,
                topic.Description, current.GetValueOrDefault(topic.Id) is var rank && rank > 0 ? rank : null)).ToList();
        var now = DateTimeOffset.UtcNow;
        var withinWindow = now >= semester.RegistrationOpensAt && now <= semester.RegistrationClosesAt;
        var message = !withinWindow
            ? now < semester.RegistrationOpensAt ? "Thời gian chọn nguyện vọng chưa bắt đầu." : "Đợt đăng ký đã đóng. Bạn vẫn xem được nguyện vọng đã lưu."
            : !eligible ? "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách sinh viên của đợt này."
            : string.Empty;
        return new TopicPreferencePageViewModel { SemesterId = semester.Id, SemesterName = semester.Name, CanEdit = withinWindow && eligible && topics.Count > 0, StatusMessage = message, Topics = topics };
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid semesterId, List<PreferenceSelection>? selections, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == semesterId && x.IsActive && !x.IsArchived && x.Kind == SemesterKind.Capstone, ct);
        if (semester is null || DateTimeOffset.UtcNow < semester.RegistrationOpensAt || DateTimeOffset.UtcNow > semester.RegistrationClosesAt)
        { TempData["Error"] = "Đợt đăng ký nguyện vọng hiện đã đóng."; return RedirectToAction(nameof(Index), new { semesterId }); }
        if (!ModelState.IsValid)
        { TempData["Error"] = "Thông tin nguyện vọng chưa hợp lệ. Hãy tải lại trang và thử lại."; return RedirectToAction(nameof(Index), new { semesterId }); }
        var studentId = User.GetUserId();
        if (!await eligibilityService.IsEligibleAsync(studentId, semester, ct))
        { TempData["Error"] = "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách của đợt này."; return RedirectToAction(nameof(Index), new { semesterId }); }

        var allowedTopics = await db.Topics.Where(x => x.SemesterId == semesterId && x.Status == TopicStatus.Open).Select(x => x.Id).ToListAsync(ct);
        var submitted = selections ?? [];
        if (submitted.Any(x => x.Rank < 0))
        { TempData["Error"] = "Thứ tự nguyện vọng không hợp lệ."; return RedirectToAction(nameof(Index), new { semesterId }); }
        var selected = submitted.Where(x => x.Rank > 0).ToList();
        if (selected.Any(x => !allowedTopics.Contains(x.TopicId) || x.Rank > allowedTopics.Count)
            || selected.Select(x => x.TopicId).Distinct().Count() != selected.Count)
        { TempData["Error"] = "Danh sách có đề tài đã đóng hoặc bị lặp. Hãy tải lại trang."; return RedirectToAction(nameof(Index), new { semesterId }); }
        if (selected.GroupBy(x => x.Rank).Any(x => x.Count() > 1))
        { TempData["Error"] = "Mỗi thứ tự nguyện vọng chỉ được chọn một đề tài."; return RedirectToAction(nameof(Index), new { semesterId }); }

        // Kiểm tra ràng buộc: Tất cả đề tài được chọn phải thuộc về 1 giảng viên hướng dẫn của mình
        var assignedAdvisorId = await db.SemesterStudentRecords.AsNoTracking()
            .Where(x => x.SemesterId == semesterId && x.StudentId == studentId)
            .Select(x => x.LecturerId).FirstOrDefaultAsync(ct);

        var selectedTopicIds = selected.Select(x => x.TopicId).ToList();
        var chosenLecturers = await db.Topics.Where(x => selectedTopicIds.Contains(x.Id))
            .Select(x => x.LecturerId).Distinct().ToListAsync(ct);

        if (assignedAdvisorId.HasValue && chosenLecturers.Any(lId => lId != assignedAdvisorId.Value))
        {
            TempData["Error"] = "Bạn chỉ được đăng ký các đề tài của giảng viên hướng dẫn được phân công cho mình.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        else if (!assignedAdvisorId.HasValue && chosenLecturers.Count > 1)
        {
            TempData["Error"] = "Bạn chỉ được chọn các đề tài thuộc về cùng một giảng viên hướng dẫn.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var old = await db.TopicPreferences.Where(x => x.SemesterId == semesterId && x.StudentId == studentId).ToListAsync(ct);
        db.TopicPreferences.RemoveRange(old);
        foreach (var choice in selected)
            db.TopicPreferences.Add(new TopicPreference { Id = Guid.NewGuid(), SemesterId = semesterId, StudentId = studentId, TopicId = choice.TopicId, Rank = choice.Rank, UpdatedAt = DateTimeOffset.UtcNow });
        db.AddAuditLog(this, "Cập nhật nguyện vọng đề tài", "Semester", semesterId.ToString(),
            $"Số nguyện vọng={selected.Count}; thứ tự={string.Join(",", selected.OrderBy(item => item.Rank).Select(item => $"{item.Rank}:{item.TopicId}"))}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Đã lưu {selected.Count} nguyện vọng.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }
}
