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
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        SetPage();
        var department = await DepartmentScopeAsync();
        var rows = await db.Evaluations.AsNoTracking()
            .Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Lecturer)
            .Include(item => item.Rubric)
            .Include(item => item.Submission).ThenInclude(item => item!.Milestone)
            .Where(item => department == null || item.Team.Semester.Department == department)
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
        var teamIds = await db.Teams.AsNoTracking()
            .Where(item => item.TopicId != null && (department == null || item.Semester.Department == department))
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        ViewBag.FinalGrades = await finalGrades.GetForTeamsAsync(teamIds, cancellationToken);
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportFinal(CancellationToken cancellationToken)
    {
        var department = await DepartmentScopeAsync();
        var teamIds = await db.Teams.AsNoTracking()
            .Where(item => item.TopicId != null && (department == null || item.Semester.Department == department))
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
    public async Task<IActionResult> SetPublished(Guid id, bool isPublished, CancellationToken cancellationToken)
    {
        var evaluation = await db.Evaluations.Include(item => item.Team).ThenInclude(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (evaluation is null || !evaluation.Team.Semester.IsActive || evaluation.Team.Semester.IsArchived
            || !await CanAccessTeamAsync(db, evaluation.TeamId, cancellationToken))
            return NotFound();
        evaluation.IsPublished = isPublished;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = isPublished ? "Đã công bố điểm cho sinh viên." : "Đã ẩn kết quả khỏi sinh viên.";
        return RedirectToAction(nameof(Index));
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
