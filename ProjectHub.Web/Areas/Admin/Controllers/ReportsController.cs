using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class ReportsController(AppDbContext db, UserManager<AppUser> userManager,
    CapstoneFinalGradeService capstoneFinalGrades, InternshipFinalGradeService internshipFinalGrades) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Nav"] = "reports"; ViewData["Title"] = "Thống kê và báo cáo"; ViewData["Section"] = "Báo cáo";
        var department = await CurrentDepartmentAsync();
        var semesters = await db.Semesters.AsNoTracking().Where(x => department == null || x.Department == department).OrderByDescending(x => x.AcademicYear).ThenByDescending(x => x.Name).ToListAsync(ct);
        var visibleSemesterIds = semesters.Select(x => x.Id).ToArray();
        var rows = new List<SemesterReportViewModel>();
        foreach (var s in semesters)
        {
            var progress = await GetProgressMetricsAsync(s, ct);
            var scoreSummary = await FinalizedScoresAsync(s, ct);
            rows.Add(new SemesterReportViewModel(s.Id, $"{s.CohortName} · {s.Name}", s.Kind == SemesterKind.Internship ? "Thực tập" : "Đồ án", s.AcademicYear, progress.Students, await db.Topics.CountAsync(x => x.SemesterId == s.Id, ct), progress.AssignedStudents, progress.PendingSubmissions, progress.LateSubmissions, progress.InternshipPlacements, scoreSummary.AverageScore, scoreSummary.FinalizedGrades, scoreSummary.PassRatePercent, s.PassingScore));
        }
        ViewBag.StudentTotal = await db.StudentProfiles.CountAsync(x => department == null || x.User.Department == department, ct);
        ViewBag.CompanyTotal = await db.InternshipPlacements.Where(x => visibleSemesterIds.Contains(x.SemesterId)).Select(x => x.CompanyId).Distinct().CountAsync(ct);
        ViewBag.PendingApplications = await db.InternshipApplications.CountAsync(x => x.Status == ApplicationStatus.Pending && (department == null || (x.Opportunity.Semester != null && x.Opportunity.Semester.Department == department)), ct);
        var internshipPlacements = await db.InternshipPlacements.Include(x => x.Company).Where(x => x.IsApproved && visibleSemesterIds.Contains(x.SemesterId)).ToListAsync(ct);
        var internshipEvaluations = await db.InternshipEvaluations.Where(x => x.IsPublished).ToListAsync(ct);
        ViewBag.CompanyStats = internshipPlacements.GroupBy(x => new { x.CompanyId, x.Company.Name }).Select(group =>
        {
            var placementIds = group.Select(x => x.Id).ToHashSet();
            var satisfactionScores = internshipEvaluations.Where(x => placementIds.Contains(x.PlacementId) && x.Kind == InternshipEvaluatorKind.StudentCompanyReview).Select(x => x.Score).ToList();
            var offerOutcomes = internshipEvaluations.Where(x => placementIds.Contains(x.PlacementId) && x.Kind == InternshipEvaluatorKind.CompanyMentor && x.EmploymentOffer.HasValue).Select(x => x.EmploymentOffer!.Value).ToList();
            return new CompanyInternshipStats(group.Key.Name, group.Count(), satisfactionScores.Count > 0 ? satisfactionScores.Average() : null, offerOutcomes.Count(x => x), offerOutcomes.Count > 0 ? offerOutcomes.Count(x => x) * 100m / offerOutcomes.Count : null);
        }).OrderByDescending(x => x.Placements).ThenBy(x => x.Company).ToList();
        var lecturerAccounts = (await userManager.GetUsersInRoleAsync("Lecturer"))
            .Where(x => x.IsActive && (department == null || x.Department == department)).ToList();
        var capstoneLoads = await db.Teams.Where(x => visibleSemesterIds.Contains(x.SemesterId) && x.TopicId != null)
            .Select(x => new { LecturerId = x.Topic!.LecturerId, TeamId = x.Id, Students = x.Members.Count }).ToListAsync(ct);
        var reviewerLoads = await db.ReviewerAssignments.Where(x => visibleSemesterIds.Contains(x.Team.SemesterId))
            .GroupBy(x => x.ReviewerId).Select(x => new { LecturerId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.LecturerId, x => x.Count, ct);
        var internshipLoads = await db.InternshipPlacements.Where(x => visibleSemesterIds.Contains(x.SemesterId) && x.IsApproved && x.FacultyAdvisorId != null)
            .GroupBy(x => x.FacultyAdvisorId!.Value).Select(x => new { LecturerId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.LecturerId, x => x.Count, ct);
        ViewBag.LecturerStats = lecturerAccounts.Select(lecturer => new LecturerWorkloadStats(
            lecturer.FullName,
            capstoneLoads.Count(x => x.LecturerId == lecturer.Id),
            capstoneLoads.Where(x => x.LecturerId == lecturer.Id).Sum(x => x.Students),
            internshipLoads.GetValueOrDefault(lecturer.Id),
            reviewerLoads.GetValueOrDefault(lecturer.Id)))
            .OrderByDescending(x => x.CapstoneStudents + x.InternshipStudents).ThenBy(x => x.Lecturer).ToList();
        return View((IReadOnlyList<SemesterReportViewModel>)rows);
    }
    [HttpGet]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync();
        var semesters = await db.Semesters.AsNoTracking().Where(x => department == null || x.Department == department).ToListAsync(ct); var sb = new StringBuilder(); sb.AppendLine("Đợt,Loại,Sinh viên,Đề tài,Sinh viên đã phân công,Bài nộp muộn,Hồ sơ thực tập");
        foreach (var s in semesters)
        {
            var progress = await GetProgressMetricsAsync(s, ct);
            var topics = await db.Topics.CountAsync(x => x.SemesterId == s.Id, ct);
            sb.AppendLine($"{CsvField($"{s.CohortName} {s.Name} {s.AcademicYear}")},{CsvField(s.Kind == SemesterKind.Internship ? "Thực tập" : "Đồ án")},{progress.Students},{topics},{progress.AssignedStudents},{progress.LateSubmissions},{progress.InternshipPlacements}");
        }
        await RecordExportAsync("CSV", semesters.Count, department is null, ct);
        return File(new UTF8Encoding(true).GetBytes(sb.ToString()), "text/csv; charset=utf-8", "projecthub-bao-cao.csv");
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(CancellationToken ct)
    {
        var department = await CurrentDepartmentAsync();
        var semesters = await db.Semesters.AsNoTracking().Where(x => department == null || x.Department == department).OrderBy(x => x.AcademicYear).ThenBy(x => x.Name).ToListAsync(ct);
        var semesterRows = new List<IReadOnlyList<string>> { new[] { "Đợt", "Loại", "Khoa", "Ngành", "Sinh viên đủ điều kiện", "Đề tài", "Sinh viên đã phân công", "Bài nộp quá hạn còn thiếu", "Bài nộp muộn", "Hồ sơ thực tập", "Điểm tổng kết trung bình", "Số điểm đã chốt", "Tỷ lệ đạt (%)", "Ngưỡng đạt" } };
        foreach (var semester in semesters)
        {
            var progress = await GetProgressMetricsAsync(semester, ct);
            var topicCount = await db.Topics.CountAsync(x => x.SemesterId == semester.Id, ct);
            var scoreSummary = await FinalizedScoresAsync(semester, ct);
            semesterRows.Add(new[] { $"{semester.CohortName} · {semester.Name} · {semester.AcademicYear}", semester.Kind == SemesterKind.Internship ? "Thực tập" : "Đồ án", semester.Department, semester.Major, progress.Students.ToString(), topicCount.ToString(), progress.AssignedStudents.ToString(), progress.PendingSubmissions.ToString(), progress.LateSubmissions.ToString(), progress.InternshipPlacements.ToString(), scoreSummary.AverageScore?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "", scoreSummary.FinalizedGrades.ToString(), scoreSummary.PassRatePercent?.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) ?? "", semester.PassingScore?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) ?? "" });
        }
        var companyRows = new List<IReadOnlyList<string>> { new[] { "Doanh nghiệp", "Sinh viên thực tập được duyệt", "Điểm hài lòng TB", "Có đề nghị tuyển dụng", "Tỷ lệ trong kết quả đã ghi nhận (%)" } };
        var visibleSemesterIds = semesters.Select(x => x.Id).ToArray();
        var placements = await db.InternshipPlacements.Include(x => x.Company).Where(x => x.IsApproved && visibleSemesterIds.Contains(x.SemesterId)).ToListAsync(ct);
        var evaluations = await db.InternshipEvaluations.Where(x => x.IsPublished).ToListAsync(ct);
        foreach (var group in placements.GroupBy(x => new { x.CompanyId, x.Company.Name }).OrderBy(x => x.Key.Name))
        {
            var ids = group.Select(x => x.Id).ToHashSet();
            var satisfaction = evaluations.Where(x => ids.Contains(x.PlacementId) && x.Kind == InternshipEvaluatorKind.StudentCompanyReview).Select(x => x.Score).ToList();
            var offers = evaluations.Where(x => ids.Contains(x.PlacementId) && x.Kind == InternshipEvaluatorKind.CompanyMentor && x.EmploymentOffer.HasValue).Select(x => x.EmploymentOffer!.Value).ToList();
            companyRows.Add(new[] { group.Key.Name, group.Count().ToString(), satisfaction.Count == 0 ? "" : satisfaction.Average().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), offers.Count(x => x).ToString(), offers.Count == 0 ? "" : (offers.Count(x => x) * 100m / offers.Count).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) });
        }
        var lecturerRows = new List<IReadOnlyList<string>> { new[] { "Giảng viên", "Nhóm hướng dẫn đồ án", "Sinh viên đồ án", "Sinh viên thực tập", "Nhóm phản biện" } };
        var lecturerAccounts = (await userManager.GetUsersInRoleAsync("Lecturer")).Where(x => x.IsActive && (department == null || x.Department == department)).ToList();
        var capstoneLoads = await db.Teams.Where(x => visibleSemesterIds.Contains(x.SemesterId) && x.TopicId != null)
            .Select(x => new { LecturerId = x.Topic!.LecturerId, Students = x.Members.Count }).ToListAsync(ct);
        var reviewerLoads = await db.ReviewerAssignments.Where(x => visibleSemesterIds.Contains(x.Team.SemesterId))
            .GroupBy(x => x.ReviewerId).Select(x => new { LecturerId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.LecturerId, x => x.Count, ct);
        var internshipLoads = await db.InternshipPlacements.Where(x => visibleSemesterIds.Contains(x.SemesterId) && x.IsApproved && x.FacultyAdvisorId != null)
            .GroupBy(x => x.FacultyAdvisorId!.Value).Select(x => new { LecturerId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.LecturerId, x => x.Count, ct);
        foreach (var lecturer in lecturerAccounts.OrderBy(x => x.FullName))
            lecturerRows.Add(new[] { lecturer.FullName, capstoneLoads.Count(x => x.LecturerId == lecturer.Id).ToString(), capstoneLoads.Where(x => x.LecturerId == lecturer.Id).Sum(x => x.Students).ToString(), internshipLoads.GetValueOrDefault(lecturer.Id).ToString(), reviewerLoads.GetValueOrDefault(lecturer.Id).ToString() });
        var bytes = SimpleXlsxExporter.Create(("Theo đợt", (IReadOnlyList<IReadOnlyList<string>>)semesterRows), ("Theo doanh nghiệp", (IReadOnlyList<IReadOnlyList<string>>)companyRows), ("Theo giảng viên", (IReadOnlyList<IReadOnlyList<string>>)lecturerRows));
        await RecordExportAsync("Excel", semesters.Count, department is null, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "projecthub-bao-cao.xlsx");
    }

    private async Task<SemesterProgressMetrics> GetProgressMetricsAsync(Semester semester, CancellationToken ct)
    {
        var studentCount = await db.SemesterStudentRecords.Where(item => item.SemesterId == semester.Id)
            .Select(item => item.StudentId).Distinct().CountAsync(ct);
        var teams = await db.Teams.Where(item => item.SemesterId == semester.Id && item.TopicId != null)
            .Select(item => new { item.Id, item.TopicId })
            .ToListAsync(ct);
        var teamMembers = await db.TeamMembers.Where(item => item.SemesterId == semester.Id)
            .Select(item => new { item.TeamId, item.StudentId, HasTopic = item.Team.TopicId != null })
            .ToListAsync(ct);
        var placements = await db.InternshipPlacements.Where(item => item.SemesterId == semester.Id)
            .Select(item => new { item.Id, item.StudentId, item.IsApproved }).ToListAsync(ct);

        if (studentCount == 0)
            studentCount = semester.Kind == SemesterKind.Capstone
                ? teamMembers.Select(item => item.StudentId).Distinct().Count()
                : placements.Select(item => item.StudentId).Distinct().Count();

        var assignedStudents = semester.Kind == SemesterKind.Capstone
            ? teamMembers.Where(item => item.HasTopic).Select(item => item.StudentId).Distinct().Count()
            : placements.Where(item => item.IsApproved).Select(item => item.StudentId).Distinct().Count();

        var now = DateTimeOffset.UtcNow;
        var pending = 0;
        if (semester.Kind == SemesterKind.Capstone)
        {
            var dueMilestoneIds = await db.Milestones.Where(item => item.SemesterId == semester.Id && item.DueAt <= now)
                .Select(item => item.Id).ToListAsync(ct);
            var submittedPairs = await db.Submissions.Where(item => item.Team.SemesterId == semester.Id)
                .Select(item => new { item.TeamId, item.MilestoneId }).Distinct().ToListAsync(ct);
            var submitted = submittedPairs.Select(item => (item.TeamId, item.MilestoneId)).ToHashSet();
            pending = teams.Sum(team => dueMilestoneIds.Count(milestoneId => !submitted.Contains((team.Id, milestoneId))));
        }
        else
        {
            var approvedPlacements = placements.Where(item => item.IsApproved).ToList();
            var reportKeys = await db.InternshipReports.Where(report => report.Placement.SemesterId == semester.Id)
                .Select(report => new { report.PlacementId, report.Kind }).Distinct().ToListAsync(ct);
            var submittedReports = reportKeys.Select(item => (item.PlacementId, item.Kind)).ToHashSet();
            if (semester.InternshipProgressReportDueAt is DateTimeOffset progressDue && progressDue <= now)
                pending += approvedPlacements.Count(item => !submittedReports.Contains((item.Id, InternshipReportKind.Periodic)));
            if (semester.InternshipFinalReportDueAt is DateTimeOffset finalDue && finalDue <= now)
                pending += approvedPlacements.Count(item => !submittedReports.Contains((item.Id, InternshipReportKind.Final)));
        }

        var lateSubmissions = await db.Submissions.CountAsync(item => item.Team.SemesterId == semester.Id && item.IsLate, ct)
            + await db.InternshipReports.CountAsync(item => item.Placement.SemesterId == semester.Id && item.IsLate, ct);
        return new SemesterProgressMetrics(studentCount, assignedStudents, Math.Max(0, pending), lateSubmissions, placements.Count);
    }

    private async Task RecordExportAsync(string format, int semesterCount, bool wholeSchool, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Xuất báo cáo",
            EntityType = "Báo cáo tổng hợp", EntityId = format,
            Details = $"Định dạng={format}; số đợt={semesterCount}; phạm vi={(wholeSchool ? "toàn trường" : "được phân quyền")}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task<SemesterScoreSummary> FinalizedScoresAsync(Semester semester, CancellationToken ct)
    {
        IReadOnlyList<decimal> scores;
        if (semester.Kind == SemesterKind.Capstone)
        {
            var teamIds = await db.Teams.AsNoTracking()
                .Where(item => item.SemesterId == semester.Id && item.TopicId != null)
                .Select(item => item.Id).ToListAsync(ct);
            var grades = await capstoneFinalGrades.GetForTeamsAsync(teamIds, ct);
            scores = grades.Where(item => item.Status == "Đã tổng hợp" && item.FinalScore.HasValue)
                .Select(item => item.FinalScore!.Value).ToList();
        }
        else
        {
            var grades = await internshipFinalGrades.GetForSemesterAsync(semester.Id, ct);
            scores = grades.Where(item => item.Status == "Đã tổng hợp" && item.FinalScore.HasValue)
                .Select(item => item.FinalScore!.Value).ToList();
        }

        decimal? average = scores.Count == 0 ? null : decimal.Round(scores.Average(), 2);
        var passRate = semester.PassingScore.HasValue && scores.Count > 0
            ? decimal.Round(scores.Count(score => score >= semester.PassingScore.Value) * 100m / scores.Count, 1)
            : (decimal?)null;
        return new SemesterScoreSummary(average, scores.Count, passRate);
    }

    private static string CsvField(string? value)
    {
        var text = value ?? "";
        var firstMeaningful = text.AsSpan().TrimStart();
        if (!firstMeaningful.IsEmpty && firstMeaningful[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private async Task<string?> CurrentDepartmentAsync()
    {
        if (!User.IsInRole("DepartmentHead")) return null;
        var user = await userManager.GetUserAsync(User);
        return user?.Department.Trim() ?? "";
    }

    private sealed record SemesterProgressMetrics(int Students, int AssignedStudents, int PendingSubmissions, int LateSubmissions, int InternshipPlacements);
}
