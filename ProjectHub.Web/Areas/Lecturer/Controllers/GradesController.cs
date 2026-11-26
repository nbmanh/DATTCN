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
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        SetPage("Chấm điểm");
        var lecturerId = User.GetUserId();
        var rubric = await GetPublishedRubricAsync(cancellationToken);
        if (rubric is null)
        {
            ViewBag.RubricName = null;
            return View(Array.Empty<GradeTaskItem>());
        }

        var teams = await db.Teams.AsNoTracking()
            .Include(item => item.Topic)
            .Include(item => item.Leader)
            .Include(item => item.Semester)
            .Where(item => !item.Semester.IsArchived && item.Topic != null &&
                (item.Topic.LecturerId == lecturerId || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == lecturerId) || db.DefenseCommitteeMembers.Any(member => member.DefenseSession.TeamId == item.Id && member.LecturerId == lecturerId)))
            .OrderBy(item => item.Topic!.Title)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);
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
        var completed = await db.Evaluations.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId && item.RubricId == rubric.Id && item.SubmissionId != null)
            .Select(item => new EvaluationKey(item.SubmissionId!.Value, item.Kind))
            .ToListAsync(cancellationToken);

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
        ViewData["Section"] = "Chấm điểm";
    }

    private sealed record EvaluationKey(Guid SubmissionId, EvaluationKind Kind);
}
