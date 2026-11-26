using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class CapstoneFinalGradeService(AppDbContext db)
{
    public async Task<IReadOnlyList<CapstoneFinalGradeRow>> GetForTeamsAsync(
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken cancellationToken = default)
    {
        var requestedIds = teamIds.Distinct().ToArray();
        if (requestedIds.Length == 0) return [];

        var teams = await db.Teams.AsNoTracking()
            .Where(item => requestedIds.Contains(item.Id) && item.Semester.Kind == SemesterKind.Capstone)
            .Select(item => new
            {
                item.Id,
                item.Name,
                TopicTitle = item.Topic == null ? "—" : item.Topic.Title,
                item.SemesterId,
                SemesterName = item.Semester.Name,
                item.Semester.AcademicYear,
                item.Semester.AdvisorGradeWeight,
                item.Semester.ReviewerGradeWeight,
                item.Semester.DefenseGradeWeight
            })
            .ToListAsync(cancellationToken);
        if (teams.Count == 0) return [];

        var actualTeamIds = teams.Select(item => item.Id).ToArray();
        var semesterIds = teams.Select(item => item.SemesterId).Distinct().ToArray();
        var milestones = await db.Milestones.AsNoTracking()
            .Where(item => semesterIds.Contains(item.SemesterId))
            .Select(item => new MilestoneRow(item.Id, item.SemesterId, item.DueAt))
            .ToListAsync(cancellationToken);
        var latestSubmissions = (await db.Submissions.AsNoTracking()
                .Where(item => actualTeamIds.Contains(item.TeamId))
                .OrderByDescending(item => item.VersionNumber)
                .ThenByDescending(item => item.SubmittedAt)
                .Select(item => new SubmissionRow(item.Id, item.TeamId, item.MilestoneId))
                .ToListAsync(cancellationToken))
            .GroupBy(item => new { item.TeamId, item.MilestoneId })
            .Select(group => group.First())
            .ToList();
        var submissionIds = latestSubmissions.Select(item => item.Id).ToArray();
        var evaluations = submissionIds.Length == 0
            ? new List<EvaluationRow>()
            : await db.Evaluations.AsNoTracking()
                .Where(item => item.IsPublished && item.SubmissionId.HasValue && submissionIds.Contains(item.SubmissionId.Value))
                .Select(item => new EvaluationRow(item.TeamId, item.SubmissionId!.Value, item.Kind, item.TotalScore))
                .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var rows = new List<CapstoneFinalGradeRow>(teams.Count);
        foreach (var team in teams)
        {
            var teamSubmissions = latestSubmissions.Where(item => item.TeamId == team.Id).ToList();
            var teamEvaluations = evaluations.Where(item => item.TeamId == team.Id).ToList();
            var advisorScore = AverageBySubmission(teamEvaluations, EvaluationKind.Advisor);
            var reviewerScore = AverageBySubmission(teamEvaluations, EvaluationKind.Reviewer);
            var defenseScore = AverageBySubmission(teamEvaluations, EvaluationKind.DefenseCommittee);
            var weights = new[] { team.AdvisorGradeWeight, team.ReviewerGradeWeight, team.DefenseGradeWeight };
            var weightsConfigured = weights.All(item => item.HasValue) && weights.Sum(item => item!.Value) == 100m;
            var hasRequiredScores = (team.AdvisorGradeWeight.GetValueOrDefault() == 0 || advisorScore.HasValue)
                && (team.ReviewerGradeWeight.GetValueOrDefault() == 0 || reviewerScore.HasValue)
                && (team.DefenseGradeWeight.GetValueOrDefault() == 0 || defenseScore.HasValue);
            decimal? finalScore = null;
            if (weightsConfigured && hasRequiredScores)
            {
                finalScore = decimal.Round(
                    advisorScore.GetValueOrDefault() * team.AdvisorGradeWeight!.Value / 100m
                    + reviewerScore.GetValueOrDefault() * team.ReviewerGradeWeight!.Value / 100m
                    + defenseScore.GetValueOrDefault() * team.DefenseGradeWeight!.Value / 100m,
                    2);
            }

            var semesterMilestones = milestones.Where(item => item.SemesterId == team.SemesterId).ToList();
            var allStagesSubmitted = semesterMilestones.Count > 0
                && semesterMilestones.All(item => item.DueAt <= now && teamSubmissions.Any(submission => submission.MilestoneId == item.Id));
            var status = !weightsConfigured ? "Chưa cấu hình tỷ trọng"
                : teamSubmissions.Count == 0 ? "Chưa có bài nộp"
                : !hasRequiredScores ? "Chờ đủ điểm đã công bố"
                : allStagesSubmitted ? "Đã tổng hợp"
                : "Tạm tính";

            rows.Add(new CapstoneFinalGradeRow(
                team.Id,
                team.Name,
                team.TopicTitle,
                team.SemesterName,
                team.AcademicYear,
                advisorScore,
                reviewerScore,
                defenseScore,
                finalScore,
                status));
        }

        return rows;
    }

    private static decimal? AverageBySubmission(IReadOnlyCollection<EvaluationRow> evaluations, EvaluationKind kind)
    {
        var stageScores = evaluations.Where(item => item.Kind == kind)
            .GroupBy(item => item.SubmissionId)
            .Select(group => group.Average(item => item.TotalScore))
            .ToList();
        return stageScores.Count == 0 ? null : decimal.Round(stageScores.Average(), 2);
    }

    private sealed record MilestoneRow(Guid Id, Guid SemesterId, DateTimeOffset DueAt);
    private sealed record SubmissionRow(Guid Id, Guid TeamId, Guid MilestoneId);
    private sealed record EvaluationRow(Guid TeamId, Guid SubmissionId, EvaluationKind Kind, decimal TotalScore);
}
