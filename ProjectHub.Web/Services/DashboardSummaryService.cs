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
        var courseClassCount = await db.CourseClasses.CountAsync(c => c.Semester.IsActive && !c.Semester.IsArchived
            && (department == null || c.Semester.Department == department), cancellationToken);
        var openTopicCount = await db.Topics.CountAsync(topic => topic.Status == TopicStatus.Open
            && topic.Semester.IsActive && !topic.Semester.IsArchived
            && (department == null || topic.Semester.Department == department), cancellationToken);
        var teamCount = await db.Teams.CountAsync(team => department == null || team.Semester.Department == department, cancellationToken);
        var assignedTeamCount = await db.Teams.CountAsync(team => team.TopicId != null
            && (department == null || team.Semester.Department == department), cancellationToken);
        var unassignedTeamCount = Math.Max(0, teamCount - assignedTeamCount);
        var pendingTopicCount = await db.Topics.CountAsync(topic => topic.Status == TopicStatus.Draft
            && topic.Semester.IsActive && !topic.Semester.IsArchived
            && (department == null || topic.Semester.Department == department), cancellationToken);
        var pendingAppealCount = await db.GradeAppeals.CountAsync(a => a.Status == "Đang chờ"
            && (department == null || a.Evaluation.Team.Semester.Department == department), cancellationToken);

        var semester = await db.Semesters.AsNoTracking()
            .Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone
                && (department == null || item.Department == department))
            .OrderByDescending(item => item.RegistrationOpensAt)
            .ThenByDescending(item => item.AcademicYear)
            .Select(item => new { item.Id, item.Name, item.AcademicYear })
            .FirstOrDefaultAsync(cancellationToken);

        // Course Classes Monitor
        var activeClasses = await db.CourseClasses.AsNoTracking()
            .Include(c => c.Semester)
            .Include(c => c.Lecturer)
            .Where(c => c.Semester.IsActive && !c.Semester.IsArchived && c.Semester.Kind == SemesterKind.Capstone
                && (department == null || c.Semester.Department == department))
            .OrderBy(c => c.Semester.CourseName).ThenBy(c => c.Name)
            .Take(8)
            .ToListAsync(cancellationToken);

        var classIds = activeClasses.Select(c => c.Id).ToArray();
        var classStudentRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Where(r => r.CourseClassId != null && classIds.Contains(r.CourseClassId.Value))
            .Select(r => new { r.CourseClassId, r.StudentId, r.SemesterId })
            .ToListAsync(cancellationToken);

        var allStudentIds = classStudentRecords.Select(r => r.StudentId).Distinct().ToArray();
        var groupedStudentIds = await db.TeamMembers.AsNoTracking()
            .Where(m => allStudentIds.Contains(m.StudentId))
            .Select(m => new { m.StudentId, m.SemesterId })
            .ToListAsync(cancellationToken);

        var groupedSet = groupedStudentIds.Select(m => (m.StudentId, m.SemesterId)).ToHashSet();

        var classMonitorList = activeClasses.Select(c =>
        {
            var records = classStudentRecords.Where(r => r.CourseClassId == c.Id).ToList();
            var total = records.Count;
            var grouped = records.Count(r => groupedSet.Contains((r.StudentId, r.SemesterId)));
            var ungrouped = total - grouped;
            var classTeams = (int)Math.Ceiling(grouped / (double)Math.Max(1, c.MaxTeamSize));
            return new AdminCourseClassMonitorItem(
                c.Id,
                c.SemesterId,
                c.Name,
                c.Semester.CourseName,
                c.Semester.Name,
                c.Semester.AcademicYear,
                c.Lecturer?.FullName ?? "Chưa phân công",
                c.MaxTeamSize,
                total,
                grouped,
                ungrouped,
                classTeams);
        }).ToList();

        var pendingTopicList = await db.Topics.AsNoTracking()
            .Include(t => t.Lecturer)
            .Include(t => t.Semester)
            .Where(t => t.Status == TopicStatus.Draft && (department == null || t.Semester.Department == department))
            .OrderBy(t => t.Title)
            .Take(5)
            .Select(t => new AdminPendingTopicItem(
                t.Id,
                t.Title,
                t.Lecturer.FullName,
                t.Semester.CourseName,
                t.MaxTeams))
            .ToListAsync(cancellationToken);

        return new AdminDashboardViewModel(
            studentCount,
            lecturerCount,
            courseClassCount,
            openTopicCount,
            pendingTopicCount,
            teamCount,
            assignedTeamCount,
            unassignedTeamCount,
            pendingAppealCount,
            semester?.Id,
            semester?.Name,
            semester?.AcademicYear,
            classMonitorList,
            pendingTopicList);
    }

    public async Task<LecturerDashboardViewModel> GetLecturerSummaryAsync(Guid lecturerId, CancellationToken cancellationToken = default)
    {
        var topicCount = await db.Topics.CountAsync(item => item.LecturerId == lecturerId, cancellationToken);
        var openTopicCount = await db.Topics.CountAsync(item => item.LecturerId == lecturerId && item.Status == TopicStatus.Open, cancellationToken);
        var pendingTopicCount = await db.Topics.CountAsync(item => item.LecturerId == lecturerId && item.Status == TopicStatus.Draft, cancellationToken);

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

        // My CourseClasses
        var myClasses = await db.CourseClasses.AsNoTracking()
            .Include(c => c.Semester)
            .Where(c => c.LecturerId == lecturerId && c.Semester.IsActive && !c.Semester.IsArchived)
            .OrderBy(c => c.Semester.CourseName).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        var myClassIds = myClasses.Select(c => c.Id).ToArray();
        var myStudentRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Where(r => r.CourseClassId != null && myClassIds.Contains(r.CourseClassId.Value))
            .Select(r => new { r.CourseClassId, r.StudentId, r.SemesterId })
            .ToListAsync(cancellationToken);

        var myStudentIds = myStudentRecords.Select(r => r.StudentId).Distinct().ToArray();
        var myGroupedStudentIds = await db.TeamMembers.AsNoTracking()
            .Where(m => myStudentIds.Contains(m.StudentId))
            .Select(m => new { m.StudentId, m.SemesterId })
            .ToListAsync(cancellationToken);

        var myGroupedSet = myGroupedStudentIds.Select(m => (m.StudentId, m.SemesterId)).ToHashSet();

        var classSummaries = myClasses.Select(c =>
        {
            var recs = myStudentRecords.Where(r => r.CourseClassId == c.Id).ToList();
            var total = recs.Count;
            var grouped = recs.Count(r => myGroupedSet.Contains((r.StudentId, r.SemesterId)));
            var ungrouped = total - grouped;
            var classTeams = (int)Math.Ceiling(grouped / (double)Math.Max(1, c.MaxTeamSize));
            return new LecturerClassSummaryItem(
                c.Id,
                c.SemesterId,
                c.Name,
                c.Semester.CourseName,
                c.Semester.Name,
                c.Semester.AcademicYear,
                c.MaxTeamSize,
                total,
                grouped,
                ungrouped,
                classTeams);
        }).ToList();

        var supervisedStudentsCount = myStudentRecords.Count;

        // My topics summary
        var myTopicsData = await db.Topics.AsNoTracking()
            .Include(t => t.Semester)
            .Include(t => t.Teams)
            .Where(t => t.LecturerId == lecturerId)
            .OrderBy(t => t.Title)
            .Take(6)
            .Select(t => new LecturerTopicSummaryItem(
                t.Id,
                t.Title,
                t.Semester.CourseName,
                t.Status,
                t.MaxTeams,
                t.Teams.Count,
                t.Teams.Count > 0 ? string.Join(", ", t.Teams.Select(tm => tm.Name)) : null))
            .ToListAsync(cancellationToken);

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
            openTopicCount,
            pendingTopicCount,
            teamCount,
            myClasses.Count,
            supervisedStudentsCount,
            reviewerTeamIds.Count,
            committeeTeamIds.Count,
            submissionCount,
            pendingFeedbackCount,
            pendingGradeCount,
            nextMilestone?.Title,
            nextMilestone?.DueAt,
            pendingSubmissions,
            classSummaries,
            myTopicsData);
    }

    public async Task<StudentDashboardViewModel> GetStudentSummaryAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        var profile = await db.Users.AsNoTracking()
            .Where(item => item.Id == studentId)
            .Select(item => new { item.FullName, StudentCode = item.StudentProfile == null ? null : item.StudentProfile.StudentCode })
            .FirstOrDefaultAsync(cancellationToken);

        var enrolledSemesters = await db.Semesters.AsNoTracking()
            .Include(item => item.AcademicPeriod)
            .Include(item => item.Lecturer)
            .Where(item => db.SemesterStudentRecords.Any(record => record.SemesterId == item.Id && record.StudentId == studentId)
                || db.TeamMembers.Any(member => member.SemesterId == item.Id && member.StudentId == studentId))
            .OrderByDescending(item => item.IsActive && !item.IsArchived)
            .ThenByDescending(item => item.AcademicYear)
            .ThenBy(item => item.Name)
            .ThenBy(item => item.CourseName)
            .ToListAsync(cancellationToken);

        var enrolledSemesterIds = enrolledSemesters.Select(s => s.Id).ToArray();
        var enrolledTeams = await db.Teams.AsNoTracking()
            .Include(t => t.Topic).ThenInclude(item => item!.Lecturer)
            .Include(t => t.Members)
            .Where(t => enrolledSemesterIds.Contains(t.SemesterId) && t.Members.Any(m => m.StudentId == studentId))
            .ToListAsync(cancellationToken);

        var enrolledRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.CourseClass)
            .Include(r => r.Lecturer)
            .Where(r => enrolledSemesterIds.Contains(r.SemesterId) && r.StudentId == studentId)
            .ToDictionaryAsync(r => r.SemesterId, cancellationToken);

        var enrolledCourses = enrolledSemesters
            .Where(sem => sem.IsActive && !sem.IsArchived)
            .Select(sem =>
        {
            var t = enrolledTeams.FirstOrDefault(item => item.SemesterId == sem.Id);
            enrolledRecords.TryGetValue(sem.Id, out var rec);
            var lecturerName = rec?.Lecturer?.FullName ?? sem.Lecturer?.FullName ?? "Chưa phân công";
            var className = rec?.CourseClass?.Name;
            var displayCourseName = string.IsNullOrWhiteSpace(className) ? sem.CourseName : $"{sem.CourseName} ({className})";
            return new StudentCourseWorkspaceItem(
                sem.Id,
                sem.AcademicPeriodId,
                sem.AcademicPeriod?.Name ?? sem.Name,
                sem.AcademicYear,
                displayCourseName,
                sem.CohortName,
                sem.Major,
                lecturerName,
                sem.Kind,
                sem.IsActive,
                sem.IsArchived,
                t?.Name,
                t?.Topic?.Title,
                t?.Members.Count ?? 0);
        }).ToList();

        // Prefer active enrolled capstone semester that student has team in, or any active enrolled capstone
        var semester = enrolledSemesters.FirstOrDefault(s => s.IsActive && !s.IsArchived && s.Kind == SemesterKind.Capstone && enrolledTeams.Any(t => t.SemesterId == s.Id))
            ?? enrolledSemesters.FirstOrDefault(s => s.IsActive && !s.IsArchived && s.Kind == SemesterKind.Capstone)
            ?? enrolledSemesters.FirstOrDefault()
            ?? await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone, cancellationToken);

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
            team = enrolledTeams.FirstOrDefault(item => item.SemesterId == semester.Id)
                ?? await db.Teams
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

        var bannerAds = await db.BannerAds.AsNoTracking()
            .Where(b => b.IsActive)
            .OrderBy(b => b.Order).ThenByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

        var blogPosts = await db.BlogPosts.AsNoTracking()
            .Where(b => b.IsPublished)
            .OrderBy(b => b.Order).ThenByDescending(b => b.PublishedAt)
            .ToListAsync(cancellationToken);

        var contactSetting = await db.ContactSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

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
            futureSemesters,
            enrolledCourses,
            bannerAds,
            blogPosts,
            contactSetting);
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
