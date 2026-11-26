using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class StudentsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(Guid semesterId, CancellationToken cancellationToken)
    {
        SetPage();
        var course = await GetOwnedCourseAsync(semesterId, cancellationToken);
        if (course is null) return NotFound();

        ViewBag.Course = course;
        var courses = await db.Semesters.AsNoTracking()
            .Where(item => item.LecturerId == User.GetUserId()
                || item.Topics.Any(topic => topic.LecturerId == User.GetUserId()))
            .OrderBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .Select(item => new { item.Id, Label = item.CohortName + " · " + item.CourseName + " · " + item.Name })
            .ToListAsync(cancellationToken);
        ViewBag.Courses = new SelectList(courses, "Id", "Label", semesterId);

        var records = await db.SemesterStudentRecords.AsNoTracking()
            .Where(item => item.SemesterId == semesterId)
            .Include(item => item.Student)
            .OrderBy(item => item.Student.FullName)
            .ToListAsync(cancellationToken);
        var memberships = await db.TeamMembers.AsNoTracking()
            .Where(item => item.SemesterId == semesterId)
            .Include(item => item.Student)
            .Include(item => item.Team)
            .Select(item => new
            {
                item.StudentId,
                StudentCode = item.Student.StudentProfile == null ? null : item.Student.StudentProfile.StudentCode,
                item.Student.FullName,
                item.Team.Name
            })
            .ToListAsync(cancellationToken);

        var rows = records.Select(item => new LecturerRosterRow(
                item.Id, item.StudentId, item.Student.StudentCode ?? "—", item.Student.FullName,
                memberships.FirstOrDefault(team => team.StudentId == item.StudentId)?.Name,
                item.Score, item.Note, item.UpdatedAt))
            .ToList();
        foreach (var member in memberships.Where(item => rows.All(row => row.StudentId != item.StudentId)))
            rows.Add(new LecturerRosterRow(Guid.Empty, member.StudentId, member.StudentCode ?? "—",
                member.FullName, member.Name, null, "", DateTimeOffset.MinValue));

        ViewBag.Rows = rows.OrderBy(item => item.StudentName).ToList();
        return View();
    }

    private Task<Semester?> GetOwnedCourseAsync(Guid id, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        return db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), cancellationToken);
    }

    private void SetPage()
    {
        ViewData["Nav"] = "courses";
        ViewData["Title"] = "Danh sách sinh viên";
        ViewData["Section"] = "Sinh viên theo môn";
    }
}
