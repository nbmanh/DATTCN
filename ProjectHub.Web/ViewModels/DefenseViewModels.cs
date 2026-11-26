namespace ProjectHub.Web.ViewModels;

public sealed record DefenseCommitteePerson(string FullName, string Role);
public sealed record DefenseStudentRow(int Number, string StudentCode, string FullName);
public sealed record DefenseMinutesPage(
    Guid TeamId,
    string SemesterName,
    string AcademicYear,
    string TeamName,
    string TopicTitle,
    string AdvisorName,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string Room,
    IReadOnlyList<DefenseStudentRow> Students,
    IReadOnlyList<DefenseCommitteePerson> Committee,
    string Minutes);
