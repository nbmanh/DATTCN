namespace ProjectHub.Web.ViewModels;

public sealed record AdminDashboardViewModel(
    int StudentCount,
    int LecturerCount,
    int OpenTopicCount,
    int TeamCount,
    int PendingTopicCount,
    Guid? SemesterId,
    string? SemesterName,
    string? AcademicYear);

public sealed record LecturerDashboardViewModel(
    int TopicCount,
    int TeamCount,
    int SubmissionCount,
    int PendingFeedbackCount,
    int PendingGradeCount,
    string? NextMilestone,
    DateTimeOffset? NextMilestoneDueAt,
    IReadOnlyList<LecturerPendingSubmissionItem> PendingSubmissions);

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
    IReadOnlyList<StudentFutureSemesterItem> FutureSemesters);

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
