using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class CoursesController(AppDbContext db) : Controller
{
    [HttpGet("/Lecturer/Courses")]
    [HttpGet("/Lecturer/Courses/Index")]
    [HttpGet("/Lecturer/Semesters")]
    [HttpGet("/Lecturer/Semesters/Index")]
    public async Task<IActionResult> Index(
        string? major,
        string? cohort,
        string? period,
        string? courseName,
        Guid? courseClassId,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        SetPage("Đồ án học phần");
        var lecturerId = User.GetUserId();
        var baseQuery = db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone
                && !item.CourseName.Contains("chuyên ngành")
                && !item.CourseName.Contains("tốt nghiệp")
                && !item.CourseName.Contains("thực tập")
                && item.CourseClasses.Any(cc => cc.LecturerId == lecturerId));

        var allOfferingList = await baseQuery
            .Select(item => new {
                Major = string.IsNullOrWhiteSpace(item.Major) ? "Chung" : item.Major,
                CohortName = string.IsNullOrWhiteSpace(item.CohortName) ? "Chung" : item.CohortName,
                Period = item.AcademicYear + " · " + item.Name,
                item.CourseName
            })
            .ToListAsync(cancellationToken);

        ViewBag.Majors = allOfferingList.Select(x => x.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allOfferingList.Select(x => x.CohortName).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allOfferingList.Select(x => x.Period).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.CourseNames = allOfferingList.Select(x => x.CourseName).Distinct().OrderBy(x => x).ToList();

        string? filterYear = null;
        string? filterSemName = null;
        if (!string.IsNullOrWhiteSpace(period))
        {
            var parts = period.Split(" · ", StringSplitOptions.TrimEntries);
            if (parts.Length == 2)
            {
                filterYear = parts[0].Replace("–", "-").Replace("—", "-");
                filterSemName = parts[1];
            }
        }

        var classesQuery = db.CourseClasses.AsNoTracking()
            .Include(cc => cc.Semester)
            .Where(cc => cc.LecturerId == lecturerId || (cc.Semester != null && (cc.Semester.LecturerId == lecturerId || cc.Semester.Topics.Any(t => t.LecturerId == lecturerId))));

        if (!string.IsNullOrWhiteSpace(major))
            classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.Major == major.Trim());
        if (!string.IsNullOrWhiteSpace(cohort))
            classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.CohortName == cohort.Trim());
        if (!string.IsNullOrWhiteSpace(period))
        {
            if (filterYear != null && filterSemName != null)
                classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.Name == filterSemName && cc.Semester.AcademicYear.Replace("–", "-").Replace("—", "-") == filterYear);
            else
                classesQuery = classesQuery.Where(cc => cc.Semester != null && (cc.Semester.AcademicYear + " · " + cc.Semester.Name) == period.Trim());
        }
        if (!string.IsNullOrWhiteSpace(courseName))
            classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.CourseName == courseName.Trim());

        var userClasses = await classesQuery
            .OrderBy(cc => cc.Code)
            .Select(cc => new {
                cc.Id,
                Label = cc.Code
                    + (string.IsNullOrWhiteSpace(cc.Name) || cc.Name == cc.Code ? "" : " - " + cc.Name)
                    + (cc.Semester != null ? " (" + cc.Semester.CourseName + " - " + cc.Semester.CohortName + ")" : "")
            })
            .ToListAsync(cancellationToken);

        if (courseClassId.HasValue && !userClasses.Any(c => c.Id == courseClassId.Value))
        {
            courseClassId = null;
        }

        ViewBag.CourseClasses = new SelectList(userClasses, "Id", "Label", courseClassId);

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedCourseName = courseName;
        ViewBag.SelectedCourseClassId = courseClassId;

        var query = baseQuery;
        if (!string.IsNullOrWhiteSpace(major))
            query = query.Where(item => item.Major == major.Trim());
        if (!string.IsNullOrWhiteSpace(cohort))
            query = query.Where(item => item.CohortName == cohort.Trim());
        if (!string.IsNullOrWhiteSpace(period))
        {
            if (filterYear != null && filterSemName != null)
                query = query.Where(item => item.Name == filterSemName && item.AcademicYear.Replace("–", "-").Replace("—", "-") == filterYear);
            else
                query = query.Where(item => (item.AcademicYear + " · " + item.Name) == period.Trim());
        }
        if (!string.IsNullOrWhiteSpace(courseName))
            query = query.Where(item => item.CourseName == courseName.Trim());
        if (courseClassId.HasValue)
            query = query.Where(item => item.CourseClasses.Any(cc => cc.Id == courseClassId.Value));

        const int pageSize = 8;
        var totalCourses = await query.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)Math.Ceiling(totalCourses / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        ViewBag.Page = page;
        ViewBag.PageCount = pageCount;
        ViewBag.TotalCourses = totalCourses;

        var courses = await query
            .Include(item => item.Topics)
            .Include(item => item.CourseClasses)
            .OrderByDescending(item => item.IsActive && !item.IsArchived)
            .ThenByDescending(item => item.AcademicYear)
            .ThenByDescending(item => item.Name)
            .ThenBy(item => item.CourseName)
            .ThenBy(item => item.CohortName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return View(courses);
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "courses";
        ViewData["Title"] = title;
        ViewData["Section"] = "Lớp học phần";
    }
}
