using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ProjectHub.Web.ViewModels;

public sealed class PreferenceSelection
{
    public Guid TopicId { get; set; }
    public int Rank { get; set; }
}
public sealed class TopicPreferencePageViewModel
{
    public Guid SemesterId { get; set; }
    public string SemesterName { get; set; } = "";
    public bool CanEdit { get; set; }
    public string StatusMessage { get; set; } = "";
    public List<PreferenceTopicViewModel> Topics { get; set; } = [];
}
public sealed record PreferenceTopicViewModel(Guid TopicId, string Title, string Lecturer, string Field, string Description, int? Rank);
public sealed class AdvisorPreferencePageViewModel
{
    public Guid SemesterId { get; set; }
    public string SemesterName { get; set; } = "";
    public bool CanEdit { get; set; }
    public List<AdvisorStudentPreferenceRow> Students { get; set; } = [];
}
public sealed record AdvisorStudentPreferenceRow(Guid StudentId, string Code, string Name, string Major, decimal? Gpa, int? Rank);
public sealed class AdvisorPreferenceSelection
{
    public Guid StudentId { get; set; }
    public int Rank { get; set; }
}
public sealed record MatchingAssignmentViewModel(Guid AssignmentId, Guid TopicId, string Student, string Code, string Topic, int? Rank, bool IsLocked, IReadOnlyList<SelectListItem> AvailableTopics);
public sealed record UnassignedMatchingStudentViewModel(Guid StudentId, string Student, string Code, IReadOnlyList<SelectListItem> AvailableTopics);
public sealed record MatchingRunViewModel(Guid Id, string Semester, string Strategy, string Summary, DateTimeOffset CreatedAt, bool IsPublished, MatchingCriteria Criteria, IReadOnlyList<MatchingAssignmentViewModel> Assignments, IReadOnlyList<UnassignedMatchingStudentViewModel> Unassigned);
public sealed record MatchingPublicationReviewViewModel(
    Guid RunId,
    Guid SemesterId,
    string SemesterName,
    string Strategy,
    string Summary,
    DateTimeOffset CreatedAt,
    int LockedAssignmentCount,
    int UnassignedCount,
    IReadOnlyList<MatchingPublicationAssignmentViewModel> Assignments);
public sealed record MatchingPublicationAssignmentViewModel(string StudentCode, string StudentName, string TopicTitle, int? PreferenceRank, bool IsLocked);

public sealed record StudentMatchingResultViewModel(
    Guid SemesterId, string SemesterName, string AcademicYear, bool IsActive, bool IsArchived,
    Guid? MatchingRunId, DateTimeOffset? PublishedAt, string? Summary,
    Guid? AssignmentId, string? TopicTitle, int? PreferenceRank, bool StudentConfirmed);
public sealed record InternshipMatchingAssignmentViewModel(Guid AssignmentId, Guid OpportunityId, string Student, string Code, string Opportunity, string Company, int? Rank, bool IsLocked, IReadOnlyList<SelectListItem> AvailableOpportunities);
public sealed record UnassignedInternshipStudentViewModel(Guid StudentId, string Student, string Code, IReadOnlyList<SelectListItem> AvailableOpportunities);
public sealed record InternshipMatchingRunViewModel(Guid Id, string Semester, string Strategy, string Summary, DateTimeOffset CreatedAt, bool IsPublished, MatchingCriteria Criteria, IReadOnlyList<InternshipMatchingAssignmentViewModel> Assignments, IReadOnlyList<UnassignedInternshipStudentViewModel> Unassigned);
public sealed record InternshipMatchingPublicationReviewViewModel(
    Guid RunId,
    Guid SemesterId,
    string SemesterName,
    string Strategy,
    string Summary,
    DateTimeOffset CreatedAt,
    int LockedAssignmentCount,
    int UnassignedCount,
    IReadOnlyList<InternshipMatchingPublicationAssignmentViewModel> Assignments);
public sealed record InternshipMatchingPublicationAssignmentViewModel(string StudentCode, string StudentName, string OpportunityTitle, string Company, int? PreferenceRank, bool IsLocked);

public sealed class RunMatchingInput
{
    [Required] public Guid SemesterId { get; set; }
    [Required] public Models.Entities.MatchingStrategy Strategy { get; set; }
    public Guid? BaseRunId { get; set; }
    public MatchingCriteria Criteria { get; set; } = new();
}

public sealed class MatchingCriteria
{
    [Range(0, 100)] public int StudentPreferenceWeight { get; set; } = 45;
    [Range(0, 100)] public int LecturerPreferenceWeight { get; set; } = 20;
    [Range(0, 100)] public int GpaWeight { get; set; } = 20;
    [Range(0, 100)] public int RegistrationTimeWeight { get; set; } = 10;
    [Range(0, 100)] public int SkillFitWeight { get; set; } = 5;

    public int TotalWeight => StudentPreferenceWeight + LecturerPreferenceWeight + GpaWeight + RegistrationTimeWeight + SkillFitWeight;
}
