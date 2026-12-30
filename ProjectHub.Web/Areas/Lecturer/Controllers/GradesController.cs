using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class GradesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(
        string? major,
        string? cohort,
        string? period,
        string? courseName,
        string? search,
        CancellationToken cancellationToken)
    {
        SetPage("Điểm");
        var lecturerId = User.GetUserId();
        var rubric = await GetPublishedRubricAsync(cancellationToken);
        if (rubric is null)
        {
            ViewBag.RubricName = null;
            return View(Array.Empty<GradeTaskItem>());
        }

        var allTeams = await db.Teams.AsNoTracking()
            .Include(item => item.Topic)
            .Include(item => item.Leader)
            .Include(item => item.Members).ThenInclude(m => m.Student).ThenInclude(s => s.StudentProfile)
            .Include(item => item.Semester)
            .Where(item => !item.Semester.IsArchived && item.Topic != null &&
                (item.Topic.LecturerId == lecturerId || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == lecturerId) || db.DefenseCommitteeMembers.Any(member => member.DefenseSession.TeamId == item.Id && member.LecturerId == lecturerId)))
            .OrderBy(item => item.Topic!.Title)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);

        ViewBag.Majors = allTeams.Select(t => string.IsNullOrWhiteSpace(t.Semester.Major) ? "Chung" : t.Semester.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allTeams.Select(t => string.IsNullOrWhiteSpace(t.Semester.CohortName) ? "Chung" : t.Semester.CohortName).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allTeams.Select(t => $"{t.Semester.AcademicYear} · {t.Semester.Name}").Distinct().OrderByDescending(x => x).ToList();
        ViewBag.CourseNames = allTeams.Select(t => t.Semester.CourseName).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedCourseName = courseName;
        ViewBag.SelectedSearch = search;

        var filteredTeams = allTeams.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(major))
            filteredTeams = filteredTeams.Where(t => (string.IsNullOrWhiteSpace(t.Semester.Major) ? "Chung" : t.Semester.Major).Equals(major.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(cohort))
            filteredTeams = filteredTeams.Where(t => (string.IsNullOrWhiteSpace(t.Semester.CohortName) ? "Chung" : t.Semester.CohortName).Equals(cohort.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(period))
            filteredTeams = filteredTeams.Where(t => $"{t.Semester.AcademicYear} · {t.Semester.Name}".Equals(period.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(courseName))
            filteredTeams = filteredTeams.Where(t => t.Semester.CourseName.Equals(courseName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filteredTeams = filteredTeams.Where(t => t.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (t.Topic?.Title?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
        }

        var teams = filteredTeams.ToList();
        var reviewerTeamIds = await db.ReviewerAssignments.AsNoTracking()
            .Where(item => item.ReviewerId == lecturerId)
            .Select(item => item.TeamId)
            .ToListAsync(cancellationToken);
        var committeeTeamIds = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId)
            .Select(item => item.DefenseSession.TeamId)
            .ToListAsync(cancellationToken);
        var teamIds = teams.Select(item => item.Id).ToArray();
        var submissions = await db.Submissions.AsNoTracking().Include(item => item.Milestone)
            .Where(item => teamIds.Contains(item.TeamId))
            .OrderByDescending(item => item.VersionNumber).ThenByDescending(item => item.SubmittedAt)
            .ToListAsync(cancellationToken);
        var latestByTeam = submissions.GroupBy(item => item.TeamId)
            .ToDictionary(group => group.Key, group => group.GroupBy(item => item.MilestoneId)
                .Select(milestone => milestone.First()).ToList());
        var existingEvals = await db.Evaluations.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId && teamIds.Contains(item.TeamId))
            .OrderByDescending(item => item.EvaluatedAt)
            .ToListAsync(cancellationToken);
        var completed = existingEvals
            .Where(item => item.RubricId == rubric.Id && item.SubmissionId != null)
            .Select(item => new EvaluationKey(item.SubmissionId!.Value, item.Kind))
            .ToList();
        ViewBag.TeamProgressScores = submissions
            .Where(s => s.ProgressScore.HasValue)
            .GroupBy(s => s.TeamId)
            .ToDictionary(g => g.Key, g => Math.Round(g.Average(s => s.ProgressScore!.Value), 2));
        ViewBag.TeamScores = existingEvals
            .GroupBy(e => (e.TeamId, e.Kind))
            .ToDictionary(g => g.Key, g => (g.First().TotalScore, g.First().IsPublished));
        ViewBag.TeamMembers = teams.ToDictionary(
            t => t.Id,
            t => string.Join(", ", t.Members.Select(m =>
            {
                var code = m.Student.StudentProfile?.StudentCode ?? m.Student.StudentCode ?? m.Student.UserName;
                return $"{m.Student.FullName} ({code})";
            })));

        var tasks = new List<GradeTaskItem>();
        foreach (var team in teams)
        {
            latestByTeam.TryGetValue(team.Id, out var teamSubmissions);
            if (team.Topic!.LecturerId == lecturerId)
                AddTasks(tasks, team, EvaluationKind.Advisor, teamSubmissions, completed);
            if (reviewerTeamIds.Contains(team.Id))
                AddTasks(tasks, team, EvaluationKind.Reviewer, teamSubmissions, completed);
            if (committeeTeamIds.Contains(team.Id))
                AddTasks(tasks, team, EvaluationKind.DefenseCommittee, teamSubmissions, completed);
        }

        ViewBag.RubricName = rubric.Name;
        return View(tasks);
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid teamId, Guid submissionId, EvaluationKind kind, CancellationToken cancellationToken)
    {
        SetPage("Chấm điểm nhóm");
        var lecturerId = User.GetUserId();
        var team = await db.Teams.Include(item => item.Topic).Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == teamId, cancellationToken);
        if (team?.Topic is null || !team.Semester.IsActive || team.Semester.IsArchived
            || !await IsAuthorizedEvaluatorAsync(team, lecturerId, kind, cancellationToken))
            return NotFound();
        var submission = await db.Submissions.AsNoTracking().Include(item => item.Milestone)
            .FirstOrDefaultAsync(item => item.Id == submissionId && item.TeamId == team.Id, cancellationToken);
        if (submission is null)
        {
            TempData["Error"] = "Không tìm thấy phiên bản bài nộp này.";
            return RedirectToAction(nameof(Index));
        }
        if (await LatestSubmissionIdAsync(team.Id, submission.MilestoneId, cancellationToken) != submission.Id)
        {
            TempData["Error"] = "Nhóm đã nộp phiên bản mới hơn ở mốc này. Hãy chấm phiên bản mới nhất.";
            return RedirectToAction(nameof(Index));
        }

        var rubric = await GetPublishedRubricAsync(cancellationToken);
        if (rubric is null || rubric.Criteria.Count == 0 || rubric.Criteria.Sum(item => item.WeightPercentage) != 100m)
        {
            TempData["Error"] = "Chưa có rubric hợp lệ được công bố. Vui lòng liên hệ giáo vụ.";
            return RedirectToAction(nameof(Index));
        }
        if (await db.Evaluations.AnyAsync(item => item.SubmissionId == submission.Id && item.RubricId == rubric.Id
                && item.Kind == kind && item.LecturerId == lecturerId, cancellationToken))
        {
            TempData["Error"] = "Bạn đã lưu phiếu chấm cho phiên bản bài nộp này.";
            return RedirectToAction(nameof(Index));
        }

        return View(BuildGradeForm(team, rubric, kind, submission));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(GradeFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage("Chấm điểm nhóm");
        var lecturerId = User.GetUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var team = await db.Teams.Include(item => item.Topic).Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == model.TeamId, cancellationToken);
        if (team?.Topic is null || !team.Semester.IsActive || team.Semester.IsArchived
            || !await IsAuthorizedEvaluatorAsync(team, lecturerId, model.Kind, cancellationToken))
            return NotFound();

        var rubric = await GetPublishedRubricAsync(cancellationToken);
        if (rubric is null || rubric.Id != model.RubricId)
            ModelState.AddModelError(string.Empty, "Rubric đã thay đổi hoặc chưa được công bố. Hãy tải lại phiếu chấm.");
        var submission = await db.Submissions.AsNoTracking().Include(item => item.Milestone)
            .FirstOrDefaultAsync(item => item.Id == model.SubmissionId && item.TeamId == team.Id, cancellationToken);
        if (submission is null)
        {
            TempData["Error"] = "Không tìm thấy phiên bản bài nộp để chấm.";
            return RedirectToAction(nameof(Index));
        }
        if (await LatestSubmissionIdAsync(team.Id, submission.MilestoneId, cancellationToken) != submission.Id)
            ModelState.AddModelError(string.Empty, "Nhóm vừa nộp phiên bản mới ở mốc này. Hãy tải lại phiếu chấm.");
        if (!Enum.IsDefined(model.Kind))
            ModelState.AddModelError(nameof(model.Kind), "Vai trò chấm điểm không hợp lệ.");

        rubric ??= new Rubric { Id = Guid.Empty, Name = "", Criteria = [] };
        var criteria = rubric.Criteria.OrderBy(item => item.Id).ToList();
        model.Lines ??= [];
        var submittedIds = model.Lines.Select(item => item.CriterionId).ToList();
        if (submittedIds.Count != criteria.Count || submittedIds.Distinct().Count() != criteria.Count ||
            !submittedIds.ToHashSet().SetEquals(criteria.Select(item => item.Id)))
        {
            ModelState.AddModelError(string.Empty, "Danh sách tiêu chí chấm không khớp rubric. Hãy tải lại phiếu chấm.");
        }

        foreach (var line in model.Lines)
        {
            var criterion = criteria.FirstOrDefault(item => item.Id == line.CriterionId);
            if (criterion is not null && (line.Score < 0 || line.Score > criterion.MaxScore))
                ModelState.AddModelError(string.Empty, $"Điểm \"{criterion.Name}\" phải từ 0 đến {criterion.MaxScore}.");
        }
        if (!ModelState.IsValid)
            return View(BuildGradeForm(team, rubric, model.Kind, submission, model.Lines));

        if (await db.Evaluations.AnyAsync(item => item.SubmissionId == submission.Id && item.RubricId == rubric.Id
                && item.Kind == model.Kind && item.LecturerId == lecturerId, cancellationToken))
        {
            TempData["Error"] = "Phiếu chấm này vừa được lưu ở một phiên khác.";
            return RedirectToAction(nameof(Index));
        }

        var linesById = model.Lines.ToDictionary(item => item.CriterionId);
        var total = criteria.Sum(criterion =>
            (linesById[criterion.Id].Score / criterion.MaxScore) * 10m * (criterion.WeightPercentage / 100m));

        var evaluation = new Evaluation
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            LecturerId = lecturerId,
            SubmissionId = submission.Id,
            Kind = model.Kind,
            RubricId = rubric.Id,
            RubricVersion = rubric.Version,
            EvaluatedAt = DateTimeOffset.UtcNow,
            TotalScore = decimal.Round(total, 2),
            IsPublished = false,
            Grades = criteria.Select(criterion => new Grade
            {
                Id = Guid.NewGuid(),
                CriterionId = criterion.Id,
                Score = linesById[criterion.Id].Score,
                Comment = linesById[criterion.Id].Comment?.Trim() ?? ""
            }).ToList()
        };
        db.Evaluations.Add(evaluation);
        db.AddAuditLog(this, "Chấm điểm đồ án", "Evaluation", evaluation.Id.ToString(),
            $"Nhóm={team.Name}; bài nộp={submission.Id}; vai trò chấm={model.Kind}; điểm={evaluation.TotalScore:0.00}; rubric={rubric.Name} v{rubric.Version}");
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Phiếu chấm đã được lưu ở một phiên khác. Hãy tải lại danh sách.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Status"] = "Đã lưu phiếu chấm. Giáo vụ sẽ công bố kết quả cho sinh viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveQuickScore(Guid teamId, EvaluationKind kind, decimal processScore, decimal finalScore, CancellationToken cancellationToken)
    {
        if (processScore is < 0 or > 10 || finalScore is < 0 or > 10)
        {
            TempData["Error"] = "Điểm quá trình và điểm cuối kỳ phải nằm trong khoảng từ 0 đến 10.";
            return RedirectToAction(nameof(Index));
        }
        var score = Math.Round(processScore * 0.5m + finalScore * 0.5m, 2);

        var lecturerId = User.GetUserId();
        var team = await db.Teams.Include(t => t.Topic).Include(t => t.Semester)
            .FirstOrDefaultAsync(t => t.Id == teamId, cancellationToken);
        if (team?.Topic is null || !await IsAuthorizedEvaluatorAsync(team, lecturerId, kind, cancellationToken))
            return NotFound();

        var rubric = await GetPublishedRubricAsync(cancellationToken);
        if (rubric is null)
        {
            TempData["Error"] = "Chưa có phiếu chấm được công bố.";
            return RedirectToAction(nameof(Index));
        }

        var existing = await db.Evaluations.FirstOrDefaultAsync(
            e => e.TeamId == teamId && e.LecturerId == lecturerId && e.Kind == kind && e.SubmissionId == null,
            cancellationToken);

        if (existing is null)
        {
            db.Evaluations.Add(new Evaluation
            {
                Id = Guid.NewGuid(),
                TeamId = teamId,
                LecturerId = lecturerId,
                SubmissionId = null,
                Kind = kind,
                RubricId = rubric.Id,
                RubricVersion = rubric.Version,
                EvaluatedAt = DateTimeOffset.UtcNow,
                TotalScore = Math.Round(score, 2),
                IsPublished = false
            });
        }
        else
        {
            existing.TotalScore = Math.Round(score, 2);
            existing.EvaluatedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã lưu điểm {score:0.##}/10 cho nhóm {team.Name} và đẩy lên danh sách chờ Admin công bố.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadTemplate(CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var teams = await db.Teams.AsNoTracking()
            .Include(t => t.Topic)
            .Include(t => t.Members).ThenInclude(m => m.Student).ThenInclude(s => s.StudentProfile)
            .Include(t => t.Semester)
            .Where(t => !t.Semester.IsArchived && t.Topic != null &&
                (t.Topic.LecturerId == lecturerId
                    || db.ReviewerAssignments.Any(a => a.TeamId == t.Id && a.ReviewerId == lecturerId)
                    || db.DefenseCommitteeMembers.Any(m => m.DefenseSession.TeamId == t.Id && m.LecturerId == lecturerId)))
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("TenNhom,MSSV,HoTen,DeTai,DiemQuaTrinh,DiemCuoiKy");
        foreach (var t in teams)
        {
            var firstMember = t.Members.FirstOrDefault()?.Student;
            var code = firstMember?.StudentProfile?.StudentCode ?? firstMember?.StudentCode ?? "";
            var fullName = firstMember?.FullName ?? "";
            var topicTitle = (t.Topic?.Title ?? "").Replace("\"", "\"\"");
            sb.AppendLine($"\"{t.Name}\",\"{code}\",\"{fullName}\",\"{topicTitle}\",,");
        }

        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "Mau_Bang_Diem_Phan_Bien.csv");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportScores(IFormFile? file, EvaluationKind kind, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Vui lòng chọn file CSV bảng điểm.";
            return RedirectToAction(nameof(Index));
        }

        var rubric = await GetPublishedRubricAsync(cancellationToken);
        if (rubric is null)
        {
            TempData["Error"] = "Chưa có phiếu chấm được công bố.";
            return RedirectToAction(nameof(Index));
        }

        var lecturerId = User.GetUserId();
        var teams = await db.Teams
            .Include(t => t.Topic)
            .Include(t => t.Members).ThenInclude(m => m.Student).ThenInclude(s => s.StudentProfile)
            .Include(t => t.Semester)
            .Where(t => !t.Semester.IsArchived && t.Topic != null &&
                (t.Topic.LecturerId == lecturerId
                    || db.ReviewerAssignments.Any(a => a.TeamId == t.Id && a.ReviewerId == lecturerId)
                    || db.DefenseCommitteeMembers.Any(m => m.DefenseSession.TeamId == t.Id && m.LecturerId == lecturerId)))
            .ToListAsync(cancellationToken);

        var updatedCount = 0;
        using var reader = new StreamReader(file.OpenReadStream());
        var header = await reader.ReadLineAsync(cancellationToken);
        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = line.Split(',').Select(c => c.Trim().Trim('"')).ToArray();
            if (cols.Length < 6) continue;

            var teamName = cols[0];
            var studentCode = cols[1];
            if (!decimal.TryParse(cols[4], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var processScore) || processScore is < 0 or > 10)
                continue;
            if (!decimal.TryParse(cols[5], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var finalScore) || finalScore is < 0 or > 10)
                continue;
            var score = Math.Round(processScore * 0.5m + finalScore * 0.5m, 2);

            var team = teams.FirstOrDefault(t =>
                (!string.IsNullOrWhiteSpace(teamName) && t.Name.Equals(teamName, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(studentCode) && t.Members.Any(m =>
                    (m.Student.StudentProfile?.StudentCode ?? m.Student.StudentCode ?? "").Equals(studentCode, StringComparison.OrdinalIgnoreCase))));
            if (team is null || !await IsAuthorizedEvaluatorAsync(team, lecturerId, kind, cancellationToken)) continue;

            var existing = await db.Evaluations.FirstOrDefaultAsync(
                e => e.TeamId == team.Id && e.LecturerId == lecturerId && e.Kind == kind && e.SubmissionId == null,
                cancellationToken);
            if (existing is null)
            {
                db.Evaluations.Add(new Evaluation
                {
                    Id = Guid.NewGuid(),
                    TeamId = team.Id,
                    LecturerId = lecturerId,
                    SubmissionId = null,
                    Kind = kind,
                    RubricId = rubric.Id,
                    RubricVersion = rubric.Version,
                    EvaluatedAt = DateTimeOffset.UtcNow,
                    TotalScore = Math.Round(score, 2),
                    IsPublished = false
                });
            }
            else
            {
                existing.TotalScore = Math.Round(score, 2);
                existing.EvaluatedAt = DateTimeOffset.UtcNow;
            }
            updatedCount++;
        }

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã nhập điểm từ file cho {updatedCount} nhóm và đẩy lên danh sách chờ Admin công bố.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> IsAuthorizedEvaluatorAsync(Team team, Guid lecturerId, EvaluationKind kind, CancellationToken cancellationToken)
    {
        if (kind == EvaluationKind.Advisor)
            return team.Topic!.LecturerId == lecturerId;
        if (kind == EvaluationKind.Reviewer)
            return await db.ReviewerAssignments.AnyAsync(
                item => item.TeamId == team.Id && item.ReviewerId == lecturerId,
                cancellationToken);
        if (kind == EvaluationKind.DefenseCommittee)
            return await db.DefenseCommitteeMembers.AnyAsync(
                item => item.DefenseSession.TeamId == team.Id && item.LecturerId == lecturerId,
                cancellationToken);
        return false;
    }

    private Task<Rubric?> GetPublishedRubricAsync(CancellationToken cancellationToken) =>
        db.Rubrics.AsNoTracking()
            .Include(item => item.Criteria)
            .Where(item => item.IsPublished && item.Purpose == RubricPurpose.Capstone)
            .OrderByDescending(item => item.Version)
            .ThenBy(item => item.Name)
            .FirstOrDefaultAsync(cancellationToken);

    private static void AddTasks(List<GradeTaskItem> tasks, Team team, EvaluationKind kind,
        IReadOnlyCollection<Submission>? submissions, IReadOnlyCollection<EvaluationKey> completed)
    {
        if (submissions is null || submissions.Count == 0)
        {
            tasks.Add(new GradeTaskItem(team.Id, Guid.Empty, team.Name, team.Topic!.Title, team.Leader.FullName,
                "", 0, kind, false, false, team.Semester.IsActive && !team.Semester.IsArchived));
            return;
        }

        foreach (var submission in submissions)
            tasks.Add(new GradeTaskItem(team.Id, submission.Id, team.Name, team.Topic!.Title, team.Leader.FullName,
                submission.Milestone.Title, submission.VersionNumber, kind, true,
                completed.Any(item => item.SubmissionId == submission.Id && item.Kind == kind),
                team.Semester.IsActive && !team.Semester.IsArchived));
    }

    private Task<Guid> LatestSubmissionIdAsync(Guid teamId, Guid milestoneId, CancellationToken cancellationToken) =>
        db.Submissions.AsNoTracking().Where(item => item.TeamId == teamId && item.MilestoneId == milestoneId)
            .OrderByDescending(item => item.VersionNumber).ThenByDescending(item => item.SubmittedAt)
            .Select(item => item.Id).FirstAsync(cancellationToken);

    private static GradeFormViewModel BuildGradeForm(Team team, Rubric rubric, EvaluationKind kind, Submission submission, IReadOnlyCollection<GradeLineInput>? posted = null) =>
        new()
        {
            TeamId = team.Id,
            RubricId = rubric.Id,
            SubmissionId = submission.Id,
            SubmissionName = submission.OriginalFileName,
            SubmissionMilestone = submission.Milestone.Title,
            SubmissionVersion = submission.VersionNumber,
            SubmissionIsPdf = Path.GetExtension(submission.OriginalFileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase),
            Kind = kind,
            TeamName = team.Name,
            Lines = rubric.Criteria.OrderBy(item => item.Id).Select(criterion =>
            {
                var line = posted?.FirstOrDefault(item => item.CriterionId == criterion.Id);
                return new GradeLineInput
                {
                    CriterionId = criterion.Id,
                    Name = criterion.Name,
                    WeightPercentage = criterion.WeightPercentage,
                    MaxScore = criterion.MaxScore,
                    Score = line?.Score ?? 0,
                    Comment = line?.Comment ?? ""
                };
            }).ToList()
        };

    private void SetPage(string title)
    {
        ViewData["Nav"] = "grades";
        ViewData["Title"] = title;
        ViewData["Section"] = "Điểm số";
    }

    private sealed record EvaluationKey(Guid SubmissionId, EvaluationKind Kind);
}
