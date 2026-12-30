using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class ResultsController(AppDbContext db, UserManager<AppUser> users, CapstoneFinalGradeService finalGrades) : DepartmentScopedAdminController(users)
{
    public async Task<IActionResult> Index(Guid? semesterId, Guid? courseClassId, bool? isPublished, CancellationToken cancellationToken)
    {
        SetPage();
        var department = await DepartmentScopeAsync();

        var semesters = await db.Semesters.AsNoTracking()
            .Where(s => department == null || s.Department == department)
            .OrderByDescending(s => s.AcademicYear)
            .ThenByDescending(s => s.Name)
            .ThenBy(s => s.CourseName)
            .ThenBy(s => s.CohortName)
            .ToListAsync(cancellationToken);
        ViewBag.Semesters = semesters;
        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.SelectedCourseClassId = courseClassId;
        ViewBag.IsPublishedFilter = isPublished;

        List<CourseClass> courseClasses = [];
        if (semesterId.HasValue)
        {
            courseClasses = await db.CourseClasses.AsNoTracking()
                .Where(c => c.SemesterId == semesterId.Value)
                .OrderBy(c => c.Name)
                .ToListAsync(cancellationToken);
        }
        ViewBag.CourseClasses = courseClasses;

        var query = db.Evaluations.AsNoTracking()
            .Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Lecturer)
            .Include(item => item.Rubric)
            .Include(item => item.Submission).ThenInclude(item => item!.Milestone)
            .Where(item => department == null || item.Team.Semester.Department == department);

        if (semesterId.HasValue)
        {
            query = query.Where(item => item.Team.SemesterId == semesterId.Value);
        }

        if (courseClassId.HasValue)
        {
            query = query.Where(item => db.SemesterStudentRecords.Any(ssr =>
                ssr.SemesterId == item.Team.SemesterId &&
                ssr.CourseClassId == courseClassId.Value &&
                item.Team.Members.Any(tm => tm.StudentId == ssr.StudentId)));
        }

        if (isPublished.HasValue)
        {
            query = query.Where(item => item.IsPublished == isPublished.Value);
        }

        var rows = await query
            .OrderBy(item => item.IsPublished)
            .ThenByDescending(item => item.EvaluatedAt)
            .Select(item => new EvaluationResultRow(
                item.Id,
                item.Team.Name,
                item.Team.Topic == null ? "—" : item.Team.Topic.Title,
                item.Lecturer.FullName,
                item.Submission == null ? "—" : item.Submission.Milestone.Title + " · v" + item.Submission.VersionNumber,
                item.Kind,
                item.Rubric.Name,
                item.RubricVersion,
                item.TotalScore,
                item.IsPublished,
                !item.Team.Semester.IsActive || item.Team.Semester.IsArchived,
                item.EvaluatedAt))
            .ToListAsync(cancellationToken);

        var teamQuery = db.Teams.AsNoTracking()
            .Where(item => item.TopicId != null && (department == null || item.Semester.Department == department));
        if (semesterId.HasValue)
        {
            teamQuery = teamQuery.Where(item => item.SemesterId == semesterId.Value);
        }
        if (courseClassId.HasValue)
        {
            teamQuery = teamQuery.Where(item => db.SemesterStudentRecords.Any(ssr =>
                ssr.SemesterId == item.SemesterId &&
                ssr.CourseClassId == courseClassId.Value &&
                item.Members.Any(tm => tm.StudentId == ssr.StudentId)));
        }

        var teamIds = await teamQuery
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);

        ViewBag.FinalGrades = await finalGrades.GetForTeamsAsync(teamIds, cancellationToken);
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportFinal(Guid? semesterId, CancellationToken cancellationToken)
    {
        var department = await DepartmentScopeAsync();
        var teamQuery = db.Teams.AsNoTracking()
            .Where(item => item.TopicId != null && (department == null || item.Semester.Department == department));
        if (semesterId.HasValue)
        {
            teamQuery = teamQuery.Where(item => item.SemesterId == semesterId.Value);
        }

        var teamIds = await teamQuery
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var rows = await finalGrades.GetForTeamsAsync(teamIds, cancellationToken);
        var csv = new StringBuilder();
        csv.AppendLine("Năm học,Đợt,Nhóm,Đề tài,Điểm hướng dẫn,Điểm phản biện,Điểm hội đồng,Điểm cuối kỳ,Trạng thái");
        foreach (var item in rows)
        {
            csv.AppendLine(string.Join(',',
                CsvField(item.AcademicYear), CsvField(item.SemesterName), CsvField(item.TeamName), CsvField(item.TopicTitle),
                CsvField(item.AdvisorScore?.ToString("0.00")), CsvField(item.ReviewerScore?.ToString("0.00")),
                CsvField(item.DefenseScore?.ToString("0.00")), CsvField(item.FinalScore?.ToString("0.00")), CsvField(item.Status)));
        }
        return File(new UTF8Encoding(true).GetBytes(csv.ToString()), "text/csv; charset=utf-8", "projecthub-diem-cuoi-ky.csv");
    }

    [HttpGet]
    public async Task<IActionResult> PrintEvaluation(Guid id, CancellationToken ct)
    {
        var evaluation = await db.Evaluations.AsNoTracking()
            .Include(item => item.Team).ThenInclude(team => team.Topic)
            .Include(item => item.Team).ThenInclude(team => team.Semester)
            .Include(item => item.Team).ThenInclude(team => team.Members).ThenInclude(member => member.Student)
            .Include(item => item.Submission).ThenInclude(submission => submission!.Milestone)
            .Include(item => item.Lecturer).Include(item => item.Rubric)
            .Include(item => item.Grades).ThenInclude(grade => grade.Criterion)
            .FirstOrDefaultAsync(item => item.Id == id, ct);
        if (evaluation is null || !await CanAccessTeamAsync(db, evaluation.TeamId, ct)) return NotFound();
        ViewData["Title"] = "Phiếu chấm đồ án";
        return View(evaluation);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPublished(Guid id, bool isPublished, Guid? semesterId, CancellationToken cancellationToken)
    {
        var evaluation = await db.Evaluations.Include(item => item.Team).ThenInclude(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (evaluation is null || !evaluation.Team.Semester.IsActive || evaluation.Team.Semester.IsArchived
            || !await CanAccessTeamAsync(db, evaluation.TeamId, cancellationToken))
            return NotFound();
        evaluation.IsPublished = isPublished;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = isPublished ? "Đã công bố điểm cho sinh viên." : "Đã ẩn kết quả khỏi sinh viên.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishAll(Guid semesterId, CancellationToken cancellationToken)
    {
        var semester = await db.Semesters.FirstOrDefaultAsync(s => s.Id == semesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Đợt đồ án không hợp lệ hoặc đã lưu trữ.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var evaluations = await db.Evaluations
            .Include(e => e.Team)
            .Where(e => e.Team.SemesterId == semesterId && !e.IsPublished)
            .ToListAsync(cancellationToken);

        foreach (var ev in evaluations)
        {
            ev.IsPublished = true;
        }

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã công bố {evaluations.Count} phiếu đánh giá cho sinh viên đợt {semester.Name}.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    private void SetPage()
    {
        ViewData["Nav"] = "results";
        ViewData["Title"] = "Kết quả chấm";
        ViewData["Section"] = "Kết quả chấm";
    }

    private static string CsvField(string? value)
    {
        var text = value ?? "";
        var firstMeaningful = text.AsSpan().TrimStart();
        if (!firstMeaningful.IsEmpty && firstMeaningful[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
