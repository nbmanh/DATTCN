using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class AdvisorPreferencesController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken ct)
    {
        SetPage();
        var lecturerId = User.GetUserId();
        var semesters = await db.Semesters.AsNoTracking().Where(x => x.Kind == SemesterKind.Capstone &&
                (x.LecturerId == lecturerId || x.Topics.Any(t => t.LecturerId == lecturerId)))
            .OrderByDescending(x => x.IsActive).ThenByDescending(x => x.AcademicYear).ToListAsync(ct);
        var selected = semesters.FirstOrDefault(x => x.Id == semesterId) ?? semesters.FirstOrDefault(x => x.IsActive);
        ViewBag.Semesters = semesters;
        if (selected is null) return View(new AdvisorPreferencePageViewModel());
        var eligibleStudents = await GetEligibleStudentsAsync(selected, ct);
        var ranks = await db.AdvisorStudentPreferences.AsNoTracking().Where(x => x.SemesterId == selected.Id && x.LecturerId == lecturerId).ToDictionaryAsync(x => x.StudentId, x => x.Rank, ct);
        return View(new AdvisorPreferencePageViewModel
        {
            SemesterId = selected.Id,
            SemesterName = $"{selected.CohortName} · {selected.Name} · {selected.AcademicYear}",
            CanEdit = selected.IsActive && !selected.IsArchived && selected.RegistrationClosesAt >= DateTimeOffset.UtcNow,
            Students = eligibleStudents.Select(x => new AdvisorStudentPreferenceRow(x.Id, x.StudentCode ?? x.UserName ?? "", x.FullName, x.Major, x.GPA, ranks.GetValueOrDefault(x.Id))).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid semesterId, List<AdvisorPreferenceSelection>? selections, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == semesterId && x.Kind == SemesterKind.Capstone && x.IsActive && !x.IsArchived && x.RegistrationClosesAt >= DateTimeOffset.UtcNow &&
            (x.LecturerId == lecturerId || x.Topics.Any(t => t.LecturerId == lecturerId)), ct);
        if (semester is null) { TempData["Error"] = "Đợt không thuộc phạm vi của bạn hoặc đã khóa."; return RedirectToAction(nameof(Index)); }
        if (!ModelState.IsValid) { TempData["Error"] = "Thông tin xếp hạng chưa hợp lệ. Hãy tải lại trang và thử lại."; return RedirectToAction(nameof(Index), new { semesterId }); }
        var validStudents = (await GetEligibleStudentsAsync(semester, ct)).Select(x => x.Id).ToHashSet();
        var submitted = selections ?? [];
        if (submitted.Any(x => x.Rank < 0 || x.Rank > validStudents.Count || !validStudents.Contains(x.StudentId)))
        { TempData["Error"] = "Danh sách có sinh viên hoặc thứ tự ưu tiên không hợp lệ. Hãy tải lại trang."; return RedirectToAction(nameof(Index), new { semesterId }); }
        var selected = submitted.Where(x => x.Rank > 0).ToList();
        if (selected.GroupBy(x => x.Rank).Any(x => x.Count() > 1) || selected.GroupBy(x => x.StudentId).Any(x => x.Count() > 1))
        { TempData["Error"] = "Mỗi sinh viên và mỗi thứ tự ưu tiên chỉ được chọn một lần."; return RedirectToAction(nameof(Index), new { semesterId }); }
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.AdvisorStudentPreferences.Where(x => x.SemesterId == semesterId && x.LecturerId == lecturerId).ToListAsync(ct);
        db.AdvisorStudentPreferences.RemoveRange(existing);
        await db.SaveChangesAsync(ct);
        foreach (var preference in selected)
            db.AdvisorStudentPreferences.Add(new AdvisorStudentPreference { Id = Guid.NewGuid(), SemesterId = semesterId, LecturerId = lecturerId, StudentId = preference.StudentId, Rank = preference.Rank, UpdatedAt = DateTimeOffset.UtcNow });
        db.AddAuditLog(this, "Cập nhật ưu tiên sinh viên hướng dẫn", "Semester", semesterId.ToString(),
            $"Số sinh viên ưu tiên={selected.Count}; thứ tự={string.Join(",", selected.OrderBy(item => item.Rank).Select(item => $"{item.Rank}:{item.StudentId}"))}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Đã lưu xếp hạng {selected.Count} sinh viên.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    private async Task<List<AppUser>> GetEligibleStudentsAsync(Semester semester, CancellationToken ct)
    {
        var all = (await users.GetUsersInRoleAsync("Student")).Where(x => x.IsActive &&
            (!semester.MinimumGpa.HasValue || x.GPA >= semester.MinimumGpa) &&
            (!semester.MinimumCredits.HasValue || x.CompletedCredits >= semester.MinimumCredits) &&
            (string.IsNullOrWhiteSpace(semester.Department) || x.Department == semester.Department) &&
            (string.IsNullOrWhiteSpace(semester.Major) || x.Major == semester.Major)).ToList();
        var roster = await db.SemesterStudentRecords.Where(x => x.SemesterId == semester.Id).Select(x => x.StudentId).ToListAsync(ct);
        all = all.Where(x => roster.Contains(x.Id)).ToList();
        return all.OrderBy(x => x.FullName).ToList();
    }

    private void SetPage()
    {
        ViewData["Nav"] = "advisor-preferences";
        ViewData["Title"] = "Ưu tiên hướng dẫn";
        ViewData["Section"] = "Ưu tiên sinh viên";
    }
}
