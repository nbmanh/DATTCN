using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class HomeController(IDashboardSummaryService dashboardSummary, UserManager<AppUser> users, AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "home";
        ViewData["Title"] = "Tổng quan";
        ViewData["Section"] = "Tổng quan";
        string? department = null;
        if (User.IsInRole("DepartmentHead") && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager"))
        {
            department = (await users.GetUserAsync(User))?.Department?.Trim();
            if (string.IsNullOrWhiteSpace(department)) return Forbid();
        }

        if (User.IsInRole("Admin") && !User.IsInRole("DepartmentHead") && !User.IsInRole("TrainingManager"))
        {
            ViewBag.SystemUserCount = await db.Users.AsNoTracking().CountAsync(cancellationToken);
            ViewBag.SystemActiveUserCount = await db.Users.AsNoTracking().CountAsync(u => u.IsActive, cancellationToken);
            ViewBag.SystemCatalogCount = await db.AcademicCatalogEntries.AsNoTracking().CountAsync(cancellationToken);
            ViewBag.SystemAuditCount = await db.AuditLogs.AsNoTracking().CountAsync(cancellationToken);
            ViewBag.RecentAuditLogs = await db.AuditLogs.AsNoTracking()
                .OrderByDescending(a => a.CreatedAt)
                .Take(5)
                .ToListAsync(cancellationToken);
        }

        return View(await dashboardSummary.GetAdminSummaryAsync(department, cancellationToken));
    }
}
