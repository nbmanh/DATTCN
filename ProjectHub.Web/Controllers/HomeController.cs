using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Models;

namespace ProjectHub.Web.Controllers;

public sealed class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager") || User.IsInRole("DepartmentHead")) return RedirectToAction("Index", "Home", new { area = "Admin" });
        if (User.IsInRole("EnterpriseMentor")) return RedirectToAction("Index", "Opportunities", new { area = "Enterprise" });
        if (User.IsInRole("Lecturer")) return RedirectToAction("Index", "Home", new { area = "Lecturer" });
        if (User.IsInRole("Student")) return RedirectToAction("Index", "Home", new { area = "Student" });
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("AccessDenied", "Auth");
        return RedirectToAction("Login", "Auth");
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
