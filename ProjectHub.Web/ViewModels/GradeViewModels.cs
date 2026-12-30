using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class GradeFormViewModel
{
    public Guid TeamId { get; set; }
    public Guid RubricId { get; set; }
    public Guid SubmissionId { get; set; }
    public string SubmissionName { get; set; } = "";
    public string SubmissionMilestone { get; set; } = "";
    public int SubmissionVersion { get; set; }
    public bool SubmissionIsPdf { get; set; }
    public EvaluationKind Kind { get; set; }
    public string TeamName { get; set; } = "";
    public List<GradeLineInput> Lines { get; set; } = [];
}

public sealed record GradeTaskItem(Guid TeamId, Guid SubmissionId, string TeamName, string TopicTitle, string LeaderName,
    string MilestoneTitle, int SubmissionVersion, EvaluationKind Kind, bool HasSubmission, bool IsGraded,
    bool IsSemesterWritable = true);

public sealed record LecturerOption(Guid Id, string FullName);

public sealed record LecturerReviewerWorkloadItem(
    Guid Id,
    string FullName,
    string? ResearchAreas,
    int ReviewerCount,
    int AdvisorCount,
    int CommitteeCount,
    bool IsOverloaded);

public sealed record ReviewerAssignmentRow(
    Guid TeamId,
    string TeamName,
    string TopicTitle,
    string AdvisorName,
    Guid? ReviewerId,
    string? ReviewerName,
    IReadOnlyList<LecturerOption> Lecturers,
    string CourseClassName = "",
    IReadOnlyList<string>? Students = null);

public sealed record EvaluationResultRow(
    Guid EvaluationId,
    string TeamName,
    string TopicTitle,
    string LecturerName,
    string SubmissionLabel,
    EvaluationKind Kind,
    string RubricName,
    int RubricVersion,
    decimal TotalScore,
    bool IsPublished,
    bool IsReadOnly,
    DateTimeOffset EvaluatedAt);

public sealed record LecturerRosterRow(
    Guid RecordId,
    Guid StudentId,
    string StudentCode,
    string StudentName,
    string? TeamName,
    decimal? Score,
    string Note,
    DateTimeOffset UpdatedAt,
    string Email = "",
    string Phone = "",
    string Department = "",
    string Major = "",
    string AcademicClass = "",
    decimal? Gpa = null,
    int? Credits = null,
    string AttendanceState = "not-applicable",
    int AttendanceCount = 0,
    bool HasReport = false);

public sealed record StudentCourseGradeItem(
    string CohortName,
    string CourseName,
    string SemesterName,
    decimal Score,
    string Note,
    string LecturerName,
    DateTimeOffset UpdatedAt);

public sealed record CapstoneFinalGradeRow(
    Guid TeamId,
    string TeamName,
    string TopicTitle,
    string SemesterName,
    string AcademicYear,
    decimal? AdvisorScore,
    decimal? ReviewerScore,
    decimal? DefenseScore,
    decimal? FinalScore,
    string Status);

public sealed class GradeLineInput
{
    public Guid CriterionId { get; set; }
    public string Name { get; set; } = "";
    public decimal WeightPercentage { get; set; }
    public decimal MaxScore { get; set; }

    [Range(0, 10)]
    public decimal Score { get; set; }

    [StringLength(1000)]
    public string Comment { get; set; } = "";
}

public sealed class InternshipEvaluationCriterionInput
{
    public Guid CriterionId { get; set; }
    [Range(0, 100)] public decimal Score { get; set; }
    [StringLength(1000)] public string Comment { get; set; } = "";
}
