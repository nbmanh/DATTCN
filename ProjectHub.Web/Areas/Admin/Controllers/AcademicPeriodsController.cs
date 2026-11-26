using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager")]
public sealed class AcademicPeriodsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Nav"] = "semesters";
        ViewData["Title"] = "Kỳ học";
        ViewData["Section"] = "Kỳ học";
        var periods = await db.AcademicPeriods.AsNoTracking().OrderByDescending(item => item.AcademicYear)
            .ThenBy(item => item.Name).ToListAsync(ct);
        ViewBag.Usage = await db.Semesters.AsNoTracking().Where(item => item.AcademicPeriodId.HasValue)
            .GroupBy(item => item.AcademicPeriodId!.Value).Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Count, ct);
        return View(periods);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? academicYear, string? name, CancellationToken ct)
    {
        var year = academicYear?.Trim() ?? "";
        var periodName = name?.Trim() ?? "";
        if (year.Length is < 4 or > 20 || periodName.Length is < 2 or > 80
            || year.Any(char.IsControl) || periodName.Any(char.IsControl))
            TempData["Error"] = "Nhập năm học và tên kỳ học hợp lệ.";
        else if (await db.AcademicPeriods.AnyAsync(item => item.AcademicYear == year && item.Name == periodName, ct))
            TempData["Error"] = "Kỳ học này đã có trong danh mục.";
        else
        {
            db.AcademicPeriods.Add(new AcademicPeriod { Id = Guid.NewGuid(), AcademicYear = year, Name = periodName });
            db.AddAuditLog(this, "Thêm kỳ học", "AcademicPeriod", year, $"{periodName} · {year}");
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Đã thêm kỳ học.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id, CancellationToken ct)
    {
        var period = await db.AcademicPeriods.FirstOrDefaultAsync(item => item.Id == id, ct);
        if (period is null) return NotFound();
        if (period.IsActive && await db.Semesters.AnyAsync(item => item.AcademicPeriodId == id && item.IsActive && !item.IsArchived, ct))
        {
            TempData["Error"] = "Kỳ đang có đợt hoạt động nên chưa thể ngừng dùng.";
            return RedirectToAction(nameof(Index));
        }
        period.IsActive = !period.IsActive;
        await db.SaveChangesAsync(ct);
        TempData["Status"] = period.IsActive ? "Đã mở lại kỳ học." : "Đã ngừng dùng kỳ học.";
        return RedirectToAction(nameof(Index));
    }
}
