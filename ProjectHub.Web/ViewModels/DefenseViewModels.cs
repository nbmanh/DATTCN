using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed record DefenseCommitteePerson(string FullName, string Role);
public sealed record DefenseStudentRow(int Number, string StudentCode, string FullName);
public sealed record LecturerWorkloadItem(
    Guid Id,
    string FullName,
    string? ResearchAreas,
    int CommitteeCount,
    int ReviewerCount,
    int AdvisorCount,
    int TotalTeamsToGrade);

public sealed class DefenseCouncilGroupItem
{
    public string CouncilCode { get; set; } = "";
    public string Room { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public Guid? ChairId { get; set; }
    public Guid? SecretaryId { get; set; }
    public Guid? MemberId { get; set; }
    public List<CouncilLecturerItem> Committee { get; set; } = new();
    public List<CouncilTeamItem> Teams { get; set; } = new();
    public bool HasConflict { get; set; }
    public string? ConflictSummary { get; set; }
}

public sealed class CouncilLecturerItem
{
    public Guid LecturerId { get; set; }
    public string FullName { get; set; } = "";
    public CommitteeRole Role { get; set; }
    public int CurrentCouncilTeamsCount { get; set; }
}

public sealed class CouncilTeamItem
{
    public Guid TeamId { get; set; }
    public string TeamName { get; set; } = "";
    public string TopicTitle { get; set; } = "";
    public string CourseClassName { get; set; } = "";
    public Guid AdvisorId { get; set; }
    public string AdvisorName { get; set; } = "";
    public string ReviewerName { get; set; } = "";
    public List<string> Students { get; set; } = new();
    public bool HasConflictOfInterest { get; set; }
    public string? ConflictLecturerName { get; set; }
    public string Minutes { get; set; } = "";
}

public sealed class UnassignedTeamItem
{
    public Guid TeamId { get; set; }
    public string TeamName { get; set; } = "";
    public string TopicTitle { get; set; } = "";
    public string CourseClassName { get; set; } = "";
    public Guid AdvisorId { get; set; }
    public string AdvisorName { get; set; } = "";
    public string TopicField { get; set; } = "";
    public List<string> Students { get; set; } = new();
}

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
