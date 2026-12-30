using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class MatchingResultsController(AppDbContext db) : Controller
{
    public IActionResult Index(Guid? semesterId)
        => RedirectToAction("Index", "Topics", new { semesterId });
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var item = await db.MatchingAssignments.Include(x => x.MatchingRun)
            .FirstOrDefaultAsync(x => x.Id == id && x.StudentId == User.GetUserId() && x.MatchingRun.IsPublished, ct);
        if (item is null) return NotFound();
        if (!await db.Semesters.AnyAsync(x => x.Id == item.MatchingRun.SemesterId && x.IsActive && !x.IsArchived, ct))
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; kết quả chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        var publishedRuns = await db.MatchingRuns.AsNoTracking()
            .Where(run => run.IsPublished && run.SemesterId == item.MatchingRun.SemesterId)
            .Select(run => new { run.Id, run.CreatedAt }).ToListAsync(ct);
        var latestRunId = publishedRuns.OrderByDescending(run => run.CreatedAt)
            .ThenByDescending(run => run.Id).Select(run => (Guid?)run.Id).FirstOrDefault();
        if (item.MatchingRunId != latestRunId) return NotFound();
        if (!item.StudentConfirmed)
        {
            item.StudentConfirmed = true;
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = item.MatchingRun.RunById, SemesterId = item.MatchingRun.SemesterId,
                Title = "Sinh viên đã xác nhận kết quả ghép", Body = "Một sinh viên đã xác nhận đề tài được phân công.",
                Link = $"/Admin/Matching?semesterId={item.MatchingRun.SemesterId}", CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã xác nhận kết quả ghép.";
        return RedirectToAction(nameof(Index));
    }
}
