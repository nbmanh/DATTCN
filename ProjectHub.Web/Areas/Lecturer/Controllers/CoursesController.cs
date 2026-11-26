using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class CoursesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        SetPage("Đợt đồ án được phân công");
        var lecturerId = User.GetUserId();
        var courses = await db.Semesters.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId))
            .Include(item => item.Topics)
            .OrderByDescending(item => item.IsActive)
            .ThenBy(item => item.CohortName)
            .ThenBy(item => item.CourseName)
            .ToListAsync(cancellationToken);
        return View(courses);
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "courses";
        ViewData["Title"] = title;
        ViewData["Section"] = "Đợt đồ án được phân công";
    }
}
