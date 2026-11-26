namespace ProjectHub.Web.ViewModels;

public sealed record ProjectArchiveSubmissionViewModel(
    Guid Id,
    string Milestone,
    int Version,
    DateTimeOffset SubmittedAt,
    bool IsLate,
    string FileName,
    string Feedback);

public sealed record ProjectArchiveTeamViewModel(
    Guid TopicId,
    bool IsArchivePublic,
    string Semester,
    string AcademicYear,
    string Department,
    string Major,
    string Team,
    string Topic,
    IReadOnlyList<string> Members,
    IReadOnlyList<ProjectArchiveSubmissionViewModel> Submissions);

public sealed record LecturerMakeupTeamLink(Guid Id, string TeamName, string TopicTitle);

public sealed record ArchivedProjectSearchItem(
    string Semester,
    string AcademicYear,
    string Topic,
    string Field,
    string Summary);
