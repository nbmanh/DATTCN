using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class GradesController(AppDbContext db, CapstoneFinalGradeService finalGrades) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "grades";
        ViewData["Title"] = "Kết quả đánh giá";
        ViewData["Section"] = "Kết quả đánh giá";
        var studentId = User.GetUserId();
        var semesterIdsForStudent = await db.SemesterStudentRecords.AsNoTracking().Where(item => item.StudentId == studentId)
            .Select(item => item.SemesterId).Union(db.TeamMembers.AsNoTracking().Where(item => item.StudentId == studentId)
                .Select(item => item.SemesterId)).Distinct().ToListAsync(cancellationToken);
        var selectedSemesterId = semesterId ?? semesterIdsForStudent.Select(id => (Guid?)id).FirstOrDefault();
        ViewBag.Semesters = new SelectList(await db.Semesters.AsNoTracking().Where(item => semesterIdsForStudent.Contains(item.Id))
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(cancellationToken), "Id", "Label", selectedSemesterId);
        var teamIds = await db.TeamMembers.AsNoTracking()
            .Where(item => item.StudentId == studentId && (!selectedSemesterId.HasValue || item.SemesterId == selectedSemesterId))
            .Select(item => item.TeamId)
            .ToListAsync(cancellationToken);
        ViewBag.FinalGrades = await finalGrades.GetForTeamsAsync(teamIds, cancellationToken);
        var evaluations = await db.Evaluations.AsNoTracking()
            .Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Lecturer)
            .Include(item => item.Rubric)
            .Include(item => item.Submission).ThenInclude(item => item!.Milestone)
            .Include(item => item.Grades).ThenInclude(item => item.Criterion)
            .Where(item => teamIds.Contains(item.TeamId) && item.IsPublished)
            .OrderBy(item => item.Kind)
            .ToListAsync(cancellationToken);
        ViewBag.CourseGrades = await db.SemesterStudentRecords.AsNoTracking()
            .Include(item => item.Semester)
            .Include(item => item.Lecturer)
            .Where(item => item.StudentId == studentId && item.Score.HasValue
                && (!selectedSemesterId.HasValue || item.SemesterId == selectedSemesterId))
            .OrderByDescending(item => item.Semester.AcademicYear)
            .ThenBy(item => item.Semester.CohortName)
            .Select(item => new StudentCourseGradeItem(
                item.Semester.CohortName, item.Semester.CourseName, item.Semester.Name,
                item.Score!.Value, item.Note, item.Lecturer == null ? "Chưa phân công" : item.Lecturer.FullName, item.UpdatedAt))
            .ToListAsync(cancellationToken);
        return View(evaluations);
    }
}
