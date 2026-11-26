using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class ReportTemplatesController(AppDbContext db, IWebHostEnvironment environment) : Controller
{
    private const string SampleCourseName = "Thực tập chuyên ngành";

    private static readonly IReadOnlyDictionary<string, (string FileName, string DownloadName)> Templates =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["internship"] = ("Mau-bao-cao-thuc-tap.docx", "Mau-bao-cao-thuc-tap.docx"),
            ["project"] = ("Mau-bao-cao-do-an.docx", "Mau-bao-cao-do-an.docx")
        };

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (!await HasInternshipPlacementAsync(ct)) return NotFound();

        ViewData["Nav"] = "report-templates";
        ViewData["Title"] = "Mẫu báo cáo";
        ViewData["Section"] = "Mẫu báo cáo";
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Download(string kind, CancellationToken ct)
    {
        if (!await HasInternshipPlacementAsync(ct)) return NotFound();
        if (!Templates.TryGetValue(kind ?? string.Empty, out var template)) return NotFound();

        var path = Path.Combine(environment.ContentRootPath, "Resources", "ReportTemplates", template.FileName);
        if (!System.IO.File.Exists(path)) return NotFound();

        return PhysicalFile(path,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            template.DownloadName);
    }

    private Task<bool> HasInternshipPlacementAsync(CancellationToken ct) => db.InternshipPlacements
        .AnyAsync(x => x.StudentId == User.GetUserId()
            && x.Semester.Kind == SemesterKind.Internship
            && x.Semester.CourseName.Trim().ToLower() == SampleCourseName.ToLower(), ct);
}
