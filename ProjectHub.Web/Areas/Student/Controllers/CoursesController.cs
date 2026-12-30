using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class CoursesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        ViewData["Nav"] = "student-courses";
        ViewData["Title"] = "Đợt tổ chức";
        ViewData["Section"] = "Đợt tổ chức";
        var studentId = User.GetUserId();
        const int pageSize = 8;
        var semestersQuery = db.Semesters.AsNoTracking().Include(item => item.AcademicPeriod).Include(item => item.Lecturer)
            .Where(item => db.SemesterStudentRecords.Any(record => record.SemesterId == item.Id && record.StudentId == studentId)
                || db.TeamMembers.Any(member => member.SemesterId == item.Id && member.StudentId == studentId))
            .OrderByDescending(item => item.IsActive && !item.IsArchived)
            .ThenByDescending(item => item.AcademicYear).ThenBy(item => item.Name).ThenBy(item => item.CourseName);
        var semesterCount = await semestersQuery.CountAsync(ct);
        var pageCount = Math.Max(1, (int)Math.Ceiling(semesterCount / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        ViewBag.Page = page;
        ViewBag.PageCount = pageCount;
        var semesters = await semestersQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var semesterIds = semesters.Select(item => item.Id).ToArray();
        var teams = await db.Teams.AsNoTracking().Include(item => item.Topic).Include(item => item.Members)
            .Where(item => semesterIds.Contains(item.SemesterId) && item.Members.Any(member => member.StudentId == studentId))
            .ToListAsync(ct);
        var rows = semesters.Select(semester =>
        {
            var team = teams.FirstOrDefault(item => item.SemesterId == semester.Id);
            return new StudentCourseWorkspaceItem(semester.Id, semester.AcademicPeriodId,
                semester.AcademicPeriod?.Name ?? semester.Name, semester.AcademicYear, semester.CourseName,
                semester.CohortName, semester.Major, semester.Lecturer?.FullName ?? "Chưa phân công",
                semester.Kind, semester.IsActive, semester.IsArchived, team?.Name, team?.Topic?.Title,
                team?.Members.Count ?? 0);
        }).ToList();
        return View(rows);
    }
}
