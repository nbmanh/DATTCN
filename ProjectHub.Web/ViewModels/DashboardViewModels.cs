using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed record AdminDashboardViewModel(
    int StudentCount,
    int LecturerCount,
    int CourseClassCount,
    int OpenTopicCount,
    int PendingTopicCount,
    int TeamCount,
    int AssignedTeamCount,
    int UnassignedTeamCount,
    int PendingAppealCount,
    Guid? SemesterId,
    string? SemesterName,
    string? AcademicYear,
    IReadOnlyList<AdminCourseClassMonitorItem> CourseClasses,
    IReadOnlyList<AdminPendingTopicItem> PendingTopics);

public sealed record AdminCourseClassMonitorItem(
    Guid CourseClassId,
    Guid SemesterId,
    string ClassName,
    string CourseName,
    string SemesterName,
    string AcademicYear,
    string LecturerName,
    int MaxTeamSize,
    int TotalStudents,
    int GroupedStudents,
    int UngroupedStudents,
    int TeamCount);

public sealed record AdminPendingTopicItem(
    Guid TopicId,
    string Title,
    string LecturerName,
    string CourseName,
    int MaxTeams);

public sealed record LecturerDashboardViewModel(
    int TopicCount,
    int OpenTopicCount,
    int PendingTopicCount,
    int TeamCount,
    int MyClassesCount,
    int SupervisedStudentsCount,
    int ReviewerTeamCount,
    int CommitteeCount,
    int SubmissionCount,
    int PendingFeedbackCount,
    int PendingGradeCount,
    string? NextMilestone,
    DateTimeOffset? NextMilestoneDueAt,
    IReadOnlyList<LecturerPendingSubmissionItem> PendingSubmissions,
    IReadOnlyList<LecturerClassSummaryItem> MyClasses,
    IReadOnlyList<LecturerTopicSummaryItem> MyTopics);

public sealed record LecturerClassSummaryItem(
    Guid ClassId,
    Guid SemesterId,
    string ClassName,
    string CourseName,
    string SemesterName,
    string AcademicYear,
    int MaxTeamSize,
    int TotalStudents,
    int GroupedStudents,
    int UngroupedStudents,
    int TeamCount);

public sealed record LecturerTopicSummaryItem(
    Guid TopicId,
    string Title,
    string CourseName,
    TopicStatus Status,
    int MaxTeams,
    int RegisteredTeamCount,
    string? RegisteredTeamNames);

public sealed record LecturerPendingSubmissionItem(
    string TeamName,
    string MilestoneTitle,
    DateTimeOffset SubmittedAt,
    bool IsLate);

public sealed record StudentDashboardViewModel(
    string FullName,
    string? StudentCode,
    string? CurrentSemesterName,
    string? CurrentAcademicYear,
    StudentCurrentProjectItem? CurrentProject,
    StudentDeadlineItem? NextDeadline,
    IReadOnlyList<StudentDeadlineItem> Timeline,
    int CompletedMilestones,
    int TotalMilestones,
    IReadOnlyList<StudentPastProjectItem> PastProjects,
    IReadOnlyList<StudentFutureSemesterItem> FutureSemesters,
    IReadOnlyList<StudentCourseWorkspaceItem> EnrolledCourses,
    IReadOnlyList<BannerAd> Banners,
    IReadOnlyList<BlogPost> Blogs,
    DepartmentContactSetting? ContactSetting);

public sealed record StudentCurrentProjectItem(
    string TeamName,
    string? TopicTitle,
    string? LecturerName,
    int MemberCount,
    bool HasSubmittedTopic);

public sealed record StudentDeadlineItem(
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    bool IsSubmitted);

public sealed record StudentFutureSemesterItem(
    string SemesterName,
    string AcademicYear,
    DateTimeOffset RegistrationOpensAt,
    DateTimeOffset RegistrationClosesAt);

public sealed record StudentPastProjectItem(
    Guid TeamId,
    string TeamName,
    string? TopicTitle,
    string SemesterName,
    string AcademicYear,
    IReadOnlyList<StudentPublishedGradeItem> Grades);

public sealed record StudentPublishedGradeItem(
    string LecturerName,
    string EvaluationLabel,
    decimal Score,
    DateTimeOffset EvaluatedAt);
