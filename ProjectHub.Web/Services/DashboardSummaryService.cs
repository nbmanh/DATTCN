using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class DashboardSummaryService(AppDbContext db) : IDashboardSummaryService
{
    public async Task<AdminDashboardViewModel> GetAdminSummaryAsync(string? department = null, CancellationToken cancellationToken = default)
    {
        department = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        var studentCount = await CountRoleAsync("STUDENT", department, cancellationToken);
        var lecturerCount = await CountRoleAsync("LECTURER", department, cancellationToken);
        var openTopicCount = await db.Topics.CountAsync(topic => topic.Status == TopicStatus.Open
            && (department == null || topic.Semester.Department == department), cancellationToken);
        var teamCount = await db.Teams.CountAsync(team => department == null || team.Semester.Department == department, cancellationToken);
        var pendingTopicCount = await db.Topics.CountAsync(topic => topic.Status == TopicStatus.Draft
            && (department == null || topic.Semester.Department == department), cancellationToken);
        var semester = await db.Semesters.AsNoTracking()
            .Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone
                && (department == null || item.Department == department))
            .OrderByDescending(item => item.RegistrationOpensAt)
            .ThenByDescending(item => item.AcademicYear)
            .Select(item => new { item.Id, item.Name, item.AcademicYear })
            .FirstOrDefaultAsync(cancellationToken);
        return new AdminDashboardViewModel(studentCount, lecturerCount, openTopicCount, teamCount, pendingTopicCount,
            semester?.Id, semester?.Name, semester?.AcademicYear);
    }

    public async Task<LecturerDashboardViewModel> GetLecturerSummaryAsync(Guid lecturerId, CancellationToken cancellationToken = default)
    {
        var topicCount = await db.Topics.CountAsync(item => item.LecturerId == lecturerId, cancellationToken);
        var advisorTeamIds = await db.Teams.AsNoTracking()
            .Where(item => item.Topic != null && item.Topic.LecturerId == lecturerId)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var reviewerTeamIds = await db.ReviewerAssignments.AsNoTracking()
            .Where(item => item.ReviewerId == lecturerId)
            .Select(item => item.TeamId)
            .ToListAsync(cancellationToken);
        var committeeTeamIds = await db.DefenseCommitteeMembers.AsNoTracking()
            .Where(item => item.LecturerId == lecturerId)
            .Select(item => item.DefenseSession.TeamId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var teamCount = advisorTeamIds.Count;
        var teamIds = advisorTeamIds.Concat(reviewerTeamIds).Concat(committeeTeamIds).Distinct().ToList();
        var submissionCount = await db.Submissions.CountAsync(item => teamIds.Contains(item.TeamId), cancellationToken);
        var pendingFeedbackCount = await db.Submissions.CountAsync(
            item => teamIds.Contains(item.TeamId) && (item.Feedback == "" || item.Feedback == null),
            cancellationToken);
        var publishedRubricId = await db.Rubrics.AsNoTracking()
            .Where(item => item.IsPublished && item.Purpose == RubricPurpose.Capstone)
            .OrderByDescending(item => item.Version)
            .Select(item => (Guid?)item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var pendingGradeCount = 0;
        if (publishedRubricId.HasValue)
        {
            var latestSubmissions = await db.Submissions.AsNoTracking()
                .Where(item => teamIds.Contains(item.TeamId))
                .OrderByDescending(item => item.VersionNumber)
                .ThenByDescending(item => item.SubmittedAt)
                .ToListAsync(cancellationToken);
            var latestPerMilestone = latestSubmissions
                .GroupBy(item => new { item.TeamId, item.MilestoneId })
                .Select(group => group.First())
                .ToList();
            var completed = await db.Evaluations.AsNoTracking()
                .Where(item => item.LecturerId == lecturerId && item.RubricId == publishedRubricId.Value && item.SubmissionId != null)
                .Select(item => new { item.SubmissionId, item.Kind })
                .ToListAsync(cancellationToken);
            var advisorSet = advisorTeamIds.ToHashSet();
            var reviewerSet = reviewerTeamIds.ToHashSet();
            var committeeSet = committeeTeamIds.ToHashSet();
            pendingGradeCount = latestPerMilestone.Sum(submission =>
                (advisorSet.Contains(submission.TeamId) && !completed.Any(item => item.SubmissionId == submission.Id && item.Kind == EvaluationKind.Advisor) ? 1 : 0)
                + (reviewerSet.Contains(submission.TeamId) && !completed.Any(item => item.SubmissionId == submission.Id && item.Kind == EvaluationKind.Reviewer) ? 1 : 0)
                + (committeeSet.Contains(submission.TeamId) && !completed.Any(item => item.SubmissionId == submission.Id && item.Kind == EvaluationKind.DefenseCommittee) ? 1 : 0));
        }
        var pendingSubmissions = await db.Submissions.AsNoTracking()
            .Where(item => teamIds.Contains(item.TeamId) && (item.Feedback == "" || item.Feedback == null))
            .OrderByDescending(item => item.IsLate)
            .ThenBy(item => item.SubmittedAt)
            .Take(5)
            .Select(item => new LecturerPendingSubmissionItem(
                item.Team.Name,
                item.Milestone.Title,
                item.SubmittedAt,
                item.IsLate))
            .ToListAsync(cancellationToken);
        var semesterId = await db.Semesters.AsNoTracking()
            .Where(item => item.IsActive)
            .Select(item => (Guid?)item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var nextMilestone = semesterId is null
            ? null
            : await db.Milestones.AsNoTracking()
                .Where(item => item.SemesterId == semesterId && item.DueAt >= DateTimeOffset.UtcNow)
                .OrderBy(item => item.DueAt)
                .FirstOrDefaultAsync(cancellationToken);
        return new LecturerDashboardViewModel(
            topicCount,
            teamCount,
            submissionCount,
            pendingFeedbackCount,
            pendingGradeCount,
            nextMilestone?.Title,
            nextMilestone?.DueAt,
            pendingSubmissions);
    }

    public async Task<StudentDashboardViewModel> GetStudentSummaryAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        var profile = await db.Users.AsNoTracking()
            .Where(item => item.Id == studentId)
            .Select(item => new { item.FullName, StudentCode = item.StudentProfile == null ? null : item.StudentProfile.StudentCode })
            .FirstOrDefaultAsync(cancellationToken);

        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(
            item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone,
            cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var futureSemesters = await db.Semesters.AsNoTracking()
            .Where(item => !item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone && item.RegistrationOpensAt > now)
            .OrderBy(item => item.RegistrationOpensAt)
            .Select(item => new StudentFutureSemesterItem(
                item.Name,
                item.AcademicYear,
                item.RegistrationOpensAt,
                item.RegistrationClosesAt))
            .ToListAsync(cancellationToken);
        Team? team = null;
        if (semester is not null)
        {
            team = await db.Teams
                .AsNoTracking()
                .Include(item => item.Topic).ThenInclude(item => item!.Lecturer)
                .Include(item => item.Members)
                .FirstOrDefaultAsync(
                    item => item.SemesterId == semester.Id && item.Members.Any(member => member.StudentId == studentId),
                    cancellationToken);
        }

        var milestoneStatuses = semester is null || team is null
            ? []
            : await db.Milestones.AsNoTracking()
                .Where(item => item.SemesterId == semester.Id)
                .OrderBy(item => item.DueAt)
                .Select(item => new StudentDeadlineItem(
                    item.Title,
                    item.Description,
                    item.DueAt,
                    db.Submissions.Any(submission => submission.TeamId == team.Id && submission.MilestoneId == item.Id)))
                .ToListAsync(cancellationToken);

        var nextDeadline = milestoneStatuses.FirstOrDefault(item => !item.IsSubmitted);

        var publishedEvaluations = await db.Evaluations.AsNoTracking()
            .Where(item => item.IsPublished
                && !item.Team.Semester.IsActive
                && item.Team.Members.Any(member => member.StudentId == studentId))
            .OrderByDescending(item => item.EvaluatedAt)
            .Select(item => new
            {
                TeamId = item.TeamId,
                TeamName = item.Team.Name,
                TopicTitle = item.Team.Topic == null ? null : item.Team.Topic.Title,
                SemesterName = item.Team.Semester.Name,
                AcademicYear = item.Team.Semester.AcademicYear,
                LecturerName = item.Lecturer.FullName,
                item.Kind,
                item.TotalScore,
                item.EvaluatedAt
            })
            .ToListAsync(cancellationToken);

        var pastProjects = publishedEvaluations
            .GroupBy(item => item.TeamId)
            .Select(group =>
            {
                var project = group.First();
                return new StudentPastProjectItem(
                    project.TeamId,
                    project.TeamName,
                    project.TopicTitle,
                    project.SemesterName,
                    project.AcademicYear,
                    group.Select(item => new StudentPublishedGradeItem(
                        item.LecturerName,
                        item.Kind switch
                        {
                            EvaluationKind.Advisor => "Giảng viên hướng dẫn",
                            EvaluationKind.Reviewer => "Giảng viên phản biện",
                            _ => "Hội đồng bảo vệ"
                        },
                        item.TotalScore,
                        item.EvaluatedAt)).ToArray());
            })
            .OrderByDescending(item => item.Grades.Max(grade => grade.EvaluatedAt))
            .ToArray();

        return new StudentDashboardViewModel(
            profile?.FullName ?? "Sinh viên",
            profile?.StudentCode,
            semester?.Name,
            semester?.AcademicYear,
            team is null
                ? null
                : new StudentCurrentProjectItem(
                    team.Name,
                    team.Topic?.Title,
                    team.Topic?.Lecturer.FullName,
                    team.Members.Count,
                    team.TopicId is not null),
            nextDeadline,
            milestoneStatuses,
            milestoneStatuses.Count(item => item.IsSubmitted),
            milestoneStatuses.Count,
            pastProjects,
            futureSemesters);
    }

    private async Task<int> CountRoleAsync(string normalizedRoleName, string? department, CancellationToken cancellationToken)
    {
        var roleId = await db.Roles.AsNoTracking()
            .Where(role => role.NormalizedName == normalizedRoleName)
            .Select(role => role.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (roleId == Guid.Empty)
            return 0;
        var usersInScope = db.Users.AsNoTracking().Where(user => department == null || user.Department == department);
        return await db.UserRoles.AsNoTracking().Where(link => link.RoleId == roleId)
            .Join(usersInScope, link => link.UserId, user => user.Id, (link, user) => link.UserId)
            .Distinct().CountAsync(cancellationToken);
    }
}
