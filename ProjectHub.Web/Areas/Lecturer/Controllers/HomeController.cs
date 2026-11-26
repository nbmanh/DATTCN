using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class HomeController(IDashboardSummaryService dashboardSummary, UserManager<AppUser> userManager) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "home";
        ViewData["Title"] = "Tổng quan";
        ViewData["Section"] = "Tổng quan";
        var currentUser = await userManager.FindByIdAsync(User.GetUserId().ToString());
        ViewData["DisplayName"] = currentUser?.FullName ?? User.Identity?.Name;
        return View(await dashboardSummary.GetLecturerSummaryAsync(User.GetUserId(), cancellationToken));
    }
}
