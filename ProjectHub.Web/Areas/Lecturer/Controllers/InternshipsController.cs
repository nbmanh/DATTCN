using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class InternshipsController(AppDbContext db, InternshipEvaluationService internshipEvaluations) : Controller
{
    public async Task<IActionResult> Index(
        string? major,
        string? cohort,
        string? period,
        string? internshipType,
        string? search,
        CancellationToken ct)
    {
        ViewData["Nav"] = "internships";
        ViewData["Title"] = "Sinh viên thực tập";
        ViewData["Section"] = "Sinh viên thực tập";
        var allPlacements = await db.InternshipPlacements
            .Include(x => x.Company)
            .Include(x => x.Semester)
            .Include(x => x.Student).ThenInclude(s => s.StudentProfile)
            .Where(x => x.FacultyAdvisorId == User.GetUserId())
            .OrderBy(x => x.Student.FullName)
            .ToListAsync(ct);

        ViewBag.Majors = allPlacements.Select(x => string.IsNullOrWhiteSpace(x.Semester.Major) ? "Chung" : x.Semester.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allPlacements.Select(x => string.IsNullOrWhiteSpace(x.Semester.CohortName) ? "Chung" : x.Semester.CohortName).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allPlacements.Select(x => $"{x.Semester.AcademicYear} · {x.Semester.Name}").Distinct().OrderByDescending(x => x).ToList();
        ViewBag.InternshipTypes = allPlacements.Select(x => string.IsNullOrWhiteSpace(x.Semester.CourseName) ? "Thực tập tốt nghiệp" : x.Semester.CourseName).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedInternshipType = internshipType;
        ViewBag.SelectedSearch = search;

        var filtered = allPlacements.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(major))
            filtered = filtered.Where(x => (string.IsNullOrWhiteSpace(x.Semester.Major) ? "Chung" : x.Semester.Major).Equals(major.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(cohort))
            filtered = filtered.Where(x => (string.IsNullOrWhiteSpace(x.Semester.CohortName) ? "Chung" : x.Semester.CohortName).Equals(cohort.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(period))
            filtered = filtered.Where(x => $"{x.Semester.AcademicYear} · {x.Semester.Name}".Equals(period.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(internshipType))
            filtered = filtered.Where(x => (string.IsNullOrWhiteSpace(x.Semester.CourseName) ? "Thực tập tốt nghiệp" : x.Semester.CourseName).Equals(internshipType.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(x => x.Student.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (x.Student.StudentProfile?.StudentCode ?? x.Student.StudentCode ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.Company.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var placements = filtered.ToList();
        var ids = placements.Select(x => x.Id).ToList();
        var evaluations = await db.InternshipEvaluations.Where(x => ids.Contains(x.PlacementId)).ToListAsync(ct);
        var logs = await db.InternshipLogs.Include(x => x.Placement).ThenInclude(x => x.Student)
            .Include(x => x.Comments).ThenInclude(x => x.Author)
            .Where(x => ids.Contains(x.PlacementId)).OrderByDescending(x => x.WorkDate).ToListAsync(ct);
        ViewBag.Logs = logs;
        var weeklyPlans = await db.InternshipWeeklyPlans.AsNoTracking().Where(x => ids.Contains(x.PlacementId))
            .OrderBy(x => x.WeekNumber).ToListAsync(ct);
        var reports = await db.InternshipReports.Include(x => x.Placement).ThenInclude(x => x.Student)
            .Include(x => x.Comments).ThenInclude(x => x.Author)
            .Where(x => ids.Contains(x.PlacementId)).OrderByDescending(x => x.SubmittedAt).ToListAsync(ct);
        ViewBag.Reports = reports;
        ViewBag.FacultyRubric = await db.Rubrics.AsNoTracking().Include(x => x.Criteria)
            .Where(x => x.IsPublished && x.Purpose == RubricPurpose.InternshipFaculty)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);

        return View(placements.Select(x =>
        {
            var companyEval = evaluations.FirstOrDefault(e => e.PlacementId == x.Id && e.Kind == InternshipEvaluatorKind.CompanyMentor && e.IsPublished);
            var facultyEval = evaluations.FirstOrDefault(e => e.PlacementId == x.Id && e.Kind == InternshipEvaluatorKind.FacultyAdvisor && e.IsPublished);
            var companyEvalReport = reports.FirstOrDefault(r => r.PlacementId == x.Id && r.Kind == InternshipReportKind.CompanyEvaluation);
            var companyScore = companyEval?.Score;
            var facultyScore = facultyEval?.Score;
            var companyWeight = x.Semester.InternshipCompanyGradeWeight;
            var facultyWeight = x.Semester.InternshipFacultyGradeWeight;
            var weightsConfigured = companyWeight.HasValue && facultyWeight.HasValue;
            var hasRequiredCompanyScore = companyWeight.GetValueOrDefault() == 0 || companyScore.HasValue;
            var hasRequiredFacultyScore = facultyWeight.GetValueOrDefault() == 0 || facultyScore.HasValue;
            var finalScore = weightsConfigured && hasRequiredCompanyScore && hasRequiredFacultyScore
                ? decimal.Round(companyScore.GetValueOrDefault() * companyWeight!.Value / 100m
                    + facultyScore.GetValueOrDefault() * facultyWeight!.Value / 100m, 2)
                : (decimal?)null;
            var latestLog = logs.FirstOrDefault(l => l.PlacementId == x.Id);
            return new InternshipPlacementViewModel
            {
                Id = x.Id,
                Student = x.Student.FullName,
                StudentCode = x.Student.StudentProfile?.StudentCode ?? x.Student.StudentCode ?? x.Student.UserName ?? "—",
                Major = string.IsNullOrWhiteSpace(x.Semester.Major) ? "Chung" : x.Semester.Major,
                Cohort = string.IsNullOrWhiteSpace(x.Semester.CohortName) ? "Chung" : x.Semester.CohortName,
                Period = $"{x.Semester.AcademicYear} · {x.Semester.Name}",
                InternshipType = string.IsNullOrWhiteSpace(x.Semester.CourseName) ? "Thực tập tốt nghiệp" : x.Semester.CourseName,
                Company = x.Company.Name,
                CompanyMentorName = string.IsNullOrWhiteSpace(x.CompanyMentorName) ? x.Company.ContactName : x.CompanyMentorName,
                CompanyMentorEmail = string.IsNullOrWhiteSpace(x.CompanyMentorEmail) ? x.Company.ContactEmail : x.CompanyMentorEmail,
                CompanyMentorPhone = string.IsNullOrWhiteSpace(x.CompanyMentorPhone) ? x.Company.ContactPhone : x.CompanyMentorPhone,
                Semester = x.Semester.Name,
                IsApproved = x.IsApproved,
                Plan = x.Plan,
                WeeklyPlanSummary = string.Join(" · ", weeklyPlans.Where(plan => plan.PlacementId == x.Id)
                    .Select(plan => $"Tuần {plan.WeekNumber}: {plan.Goal}")),
                CompanyEvaluationReportId = companyEvalReport?.Id,
                CompanyEvaluationFileName = companyEvalReport?.OriginalFileName,
                CompanyScore = companyScore,
                FacultyScore = facultyScore,
                CompanyGradeWeight = companyWeight,
                FacultyGradeWeight = facultyWeight,
                FinalScore = finalScore,
                LatestLog = latestLog?.WorkDescription ?? "Chưa có nhật ký",
                LatestLogDate = latestLog?.WorkDate
            };
        }).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(Guid placementId, Guid rubricId, List<InternshipEvaluationCriterionInput> scores, string comments, CancellationToken ct)
    {
        var placement = await db.InternshipPlacements.Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == placementId && x.FacultyAdvisorId == User.GetUserId() && x.IsApproved, ct);
        if (placement is null) return Forbid();
        if (!placement.Semester.IsActive || placement.Semester.IsArchived) { TempData["Error"] = "Đợt đã đóng; không thể thay đổi đánh giá."; return RedirectToAction(nameof(Index)); }
        var result = await internshipEvaluations.SaveAsync(placementId, User.GetUserId(), InternshipEvaluatorKind.FacultyAdvisor, rubricId, scores, comments, null, ct);
        TempData[result.Success ? "Status" : "Error"] = result.Success ? result.Message + " Khoa sẽ công bố kết quả." : result.Message;
        return RedirectToAction(nameof(Index));
    }
}
