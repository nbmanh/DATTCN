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
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage();
        var lecturerId = User.GetUserId();
        var courses = await db.Semesters.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId
                || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                || item.CourseClasses.Any(cc => cc.LecturerId == lecturerId))
            .OrderByDescending(item => item.AcademicYear)
            .ThenByDescending(item => item.Name)
            .ThenBy(item => item.CourseName)
            .ThenBy(item => item.CohortName)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(cancellationToken);

        if (courses.Count == 0)
        {
            ViewBag.Course = null;
            ViewBag.Courses = new SelectList(courses, "Id", "Label");
            return View(new List<LecturerRosterRow>());
        }

        var effectiveSemesterId = semesterId.HasValue && semesterId != Guid.Empty
            ? semesterId.Value
            : courses.First().Id;

        var course = await GetOwnedCourseAsync(effectiveSemesterId, cancellationToken);
        if (course is null)
        {
            effectiveSemesterId = courses.First().Id;
            course = await GetOwnedCourseAsync(effectiveSemesterId, cancellationToken);
        }

        if (course is null)
        {
            ViewBag.Course = null;
            ViewBag.Courses = new SelectList(courses, "Id", "Label");
            return View(new List<LecturerRosterRow>());
        }

        ViewBag.Course = course;
        ViewBag.Courses = new SelectList(courses, "Id", "Label", effectiveSemesterId);
        semesterId = effectiveSemesterId;

        var records = await db.SemesterStudentRecords.AsNoTracking()
            .Where(item => item.SemesterId == semesterId)
            .Include(item => item.Student)
                .ThenInclude(student => student.StudentProfile)
                    .ThenInclude(profile => profile!.AcademicClass)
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
                item.Student.Email,
                item.Student.PhoneNumber,
                item.Student.Department,
                Major = item.Student.StudentProfile == null ? "" : item.Student.StudentProfile.Major,
                AcademicClass = item.Student.StudentProfile == null || item.Student.StudentProfile.AcademicClass == null
                    ? ""
                    : item.Student.StudentProfile.AcademicClass.Name,
                Gpa = item.Student.StudentProfile == null ? null : item.Student.StudentProfile.GPA,
                Credits = item.Student.StudentProfile == null ? null : item.Student.StudentProfile.CompletedCredits,
                item.Team.Name
            })
            .ToListAsync(cancellationToken);

        var reportedStudentIds = course.Kind == SemesterKind.Internship
            ? await db.InternshipReports.AsNoTracking()
                .Where(report => report.Placement.SemesterId == semesterId)
                .Select(report => report.Placement.StudentId).Distinct().ToListAsync(cancellationToken)
            : await db.TeamMembers.AsNoTracking()
                .Where(member => member.SemesterId == semesterId
                    && db.Submissions.Any(submission => submission.TeamId == member.TeamId))
                .Select(member => member.StudentId).Distinct().ToListAsync(cancellationToken);

        var internshipStudentIds = course.Kind == SemesterKind.Internship
            ? await db.InternshipPlacements.AsNoTracking().Where(placement => placement.SemesterId == semesterId)
                .Select(placement => placement.StudentId).Distinct().ToListAsync(cancellationToken)
            : new List<Guid>();
        var attendanceLogs = new List<(Guid StudentId, bool IsConfirmed, bool? WasAbsent)>();
        if (internshipStudentIds.Count > 0)
        {
            var logs = await db.InternshipLogs.AsNoTracking()
                .Where(log => internshipStudentIds.Contains(log.Placement.StudentId)
                    && log.Placement.SemesterId == semesterId)
                .Select(log => new { log.Placement.StudentId, log.IsAttendanceConfirmed, log.WasAbsent })
                .ToListAsync(cancellationToken);
            attendanceLogs = logs.Select(log => (log.StudentId, log.IsAttendanceConfirmed, log.WasAbsent)).ToList();
        }
        var attendanceByStudent = attendanceLogs.GroupBy(log => log.StudentId).ToDictionary(group => group.Key, group =>
        {
            var hasPending = group.Any(log => !log.IsConfirmed);
            var hasAbsence = group.Any(log => log.IsConfirmed && log.WasAbsent == true);
            var state = hasAbsence ? "absent" : hasPending ? "pending" : "present";
            return (State: state, Count: group.Count());
        });

        var reportedIds = reportedStudentIds.ToHashSet();
        var internshipIds = internshipStudentIds.ToHashSet();

        var rows = records.Select(item => new LecturerRosterRow(
                item.Id, item.StudentId, item.Student.StudentProfile?.StudentCode ?? item.Student.UserName ?? "—", item.Student.FullName,
                memberships.FirstOrDefault(team => team.StudentId == item.StudentId)?.Name,
                item.Score, item.Note, item.UpdatedAt,
                item.Student.Email ?? "", item.Student.PhoneNumber ?? "", item.Student.Department,
                item.Student.StudentProfile?.Major ?? "", item.Student.StudentProfile?.AcademicClass?.Name ?? "",
                item.Student.StudentProfile?.GPA, item.Student.StudentProfile?.CompletedCredits,
                !internshipIds.Contains(item.StudentId) ? "not-applicable" : attendanceByStudent.GetValueOrDefault(item.StudentId).State ?? "none",
                attendanceByStudent.GetValueOrDefault(item.StudentId).Count,
                reportedIds.Contains(item.StudentId)))
            .ToList();
        foreach (var member in memberships.Where(item => rows.All(row => row.StudentId != item.StudentId)))
            rows.Add(new LecturerRosterRow(Guid.Empty, member.StudentId, member.StudentCode ?? "—",
                member.FullName, member.Name, null, "", DateTimeOffset.MinValue,
                member.Email ?? "", member.PhoneNumber ?? "", member.Department, member.Major,
                member.AcademicClass, member.Gpa, member.Credits,
                !internshipIds.Contains(member.StudentId) ? "not-applicable" : attendanceByStudent.GetValueOrDefault(member.StudentId).State ?? "none",
                attendanceByStudent.GetValueOrDefault(member.StudentId).Count,
                reportedIds.Contains(member.StudentId)));

        ViewBag.Rows = rows.OrderBy(item => item.StudentName).ToList();
        return View();
    }

    private Task<Semester?> GetOwnedCourseAsync(Guid id, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        return db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId) || item.CourseClasses.Any(cc => cc.LecturerId == lecturerId)), cancellationToken);
    }

    private void SetPage()
    {
        ViewData["Nav"] = "courses";
        ViewData["Title"] = "Danh sách sinh viên";
        ViewData["Section"] = "Đồ án học phần";
    }
}
