using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class HomeController(IDashboardSummaryService dashboardSummary) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "home";
        ViewData["Title"] = "Trang cá nhân";
        ViewData["Section"] = "Trang cá nhân";
        return View(await dashboardSummary.GetStudentSummaryAsync(User.GetUserId(), cancellationToken));
    }
}
