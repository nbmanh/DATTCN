using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class MilestonesController(AppDbContext db, UserManager<AppUser> users) : DepartmentScopedAdminController(users)
{
    public async Task<IActionResult> Index(Guid? semesterId)
    {
        if (semesterId is null || semesterId == Guid.Empty)
            return RedirectToAction("Index", "Semesters", new { area = "Admin" });

        ViewData["Nav"] = "semesters";
        ViewData["Title"] = "Mốc nộp bài";
        ViewData["Section"] = "Đợt đồ án";
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == semesterId.Value);
        if (semester is null || !await CanAccessSemesterAsync(db, semesterId.Value, HttpContext.RequestAborted))
            return NotFound();
        ViewBag.Semester = semester;
        var items = await db.Milestones.AsNoTracking().Where(item => item.SemesterId == semesterId.Value).OrderBy(item => item.SortOrder).ToListAsync();
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == semesterId, ct);
        if (semester is null || semester.Kind != SemesterKind.Capstone || !semester.IsActive || semester.IsArchived
            || !await CanAccessSemesterAsync(db, semesterId, ct)) return NotFound();
        ViewData["Nav"] = "semesters";
        ViewData["Title"] = "Thêm mốc nộp bài";
        ViewData["Section"] = "Đợt đồ án";
        return View(new MilestoneFormViewModel { SemesterId = semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MilestoneFormViewModel model, CancellationToken ct)
    {
        ViewData["Nav"] = "semesters";
        ViewData["Title"] = "Thêm mốc nộp bài";
        ViewData["Section"] = "Đợt đồ án";
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == model.SemesterId, ct);
        if (semester is null || semester.Kind != SemesterKind.Capstone || !semester.IsActive || semester.IsArchived
            || !await CanAccessSemesterAsync(db, model.SemesterId, ct)) return NotFound();
        if (!ModelState.IsValid)
            return View(model);

        var milestone = new Milestone
        {
            Id = Guid.NewGuid(),
            SemesterId = model.SemesterId,
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            DueAt = new DateTimeOffset(model.DueAt),
            SortOrder = model.SortOrder,
            ProgressWeight = model.ProgressWeight
        };
        db.Milestones.Add(milestone);
        db.AddAuditLog(this, "Tạo mốc nộp bài", "Milestone", milestone.Id.ToString(),
            $"Đợt={semester.Name}; mốc={milestone.Title}; hạn={milestone.DueAt:O}; thứ tự={milestone.SortOrder}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã thêm mốc nộp bài.";
        return RedirectToAction(nameof(Index), new { semesterId = model.SemesterId });
    }
}
