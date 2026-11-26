using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class HomeController(IDashboardSummaryService dashboardSummary, UserManager<AppUser> users) : Controller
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

        return View(await dashboardSummary.GetAdminSummaryAsync(department, cancellationToken));
    }
}
