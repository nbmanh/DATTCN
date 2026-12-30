namespace ProjectHub.Web.Models.Entities;

public sealed class Company
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string TaxCode { get; set; } = "";
    public string Industry { get; set; } = "";
    public string Address { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string AgreementReference { get; set; } = "";
    public Guid? AccountUserId { get; set; }
    public bool IsApproved { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class InternshipOpportunity
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public string Requirements { get; set; } = "";
    public string Location { get; set; } = "";
    public string Benefits { get; set; } = "";
    public int Capacity { get; set; } = 1;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool IsApproved { get; set; }
    public bool IsOpen { get; set; }
    public ICollection<InternshipApplication> Applications { get; set; } = new List<InternshipApplication>();
}

public enum ApplicationStatus { Pending = 0, Interview = 1, Accepted = 2, Rejected = 3, Withdrawn = 4 }

public sealed class InternshipApplication
{
    public Guid Id { get; set; }
    public Guid OpportunityId { get; set; }
    public InternshipOpportunity Opportunity { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public string CoverNote { get; set; } = "";
    public string? CvStoredFileName { get; set; }
    public int PreferenceRank { get; set; } = 1;
    public ApplicationStatus Status { get; set; }
    public string CompanyFeedback { get; set; } = "";
    public DateTimeOffset AppliedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public ICollection<InternshipApplicationEvent> Events { get; set; } = new List<InternshipApplicationEvent>();
}

public sealed class InternshipApplicationEvent
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public InternshipApplication Application { get; set; } = null!;
    public Guid? ActorId { get; set; }
    public AppUser? Actor { get; set; }
    public ApplicationStatus? FromStatus { get; set; }
    public ApplicationStatus ToStatus { get; set; }
    public required string Action { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public enum InternshipPlacementStatus { Pending = 0, NeedsSupplement = 1, Approved = 2, Rejected = 3 }

public sealed class InternshipPlacement
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid? OpportunityId { get; set; }
    public InternshipOpportunity? Opportunity { get; set; }
    public Guid? FacultyAdvisorId { get; set; }
    public AppUser? FacultyAdvisor { get; set; }
    public Guid? CompanyMentorId { get; set; }
    public AppUser? CompanyMentor { get; set; }
    public string CompanyMentorName { get; set; } = "";
    public string CompanyMentorEmail { get; set; } = "";
    public string CompanyMentorPhone { get; set; } = "";
    public bool IsSelfArranged { get; set; }
    public bool IsApproved { get; set; }
    public InternshipPlacementStatus Status { get; set; } = InternshipPlacementStatus.Pending;
    public string IntroductionLetterReference { get; set; } = "";
    public DateTimeOffset? IntroductionLetterIssuedAt { get; set; }
    public string PositionTitle { get; set; } = "";
    public string JobDescription { get; set; } = "";
    public string AcceptanceLetterStoredFileName { get; set; } = "";
    public string AcceptanceLetterOriginalFileName { get; set; } = "";
    public DateTimeOffset? AcceptanceLetterUploadedAt { get; set; }
    public Guid? AcceptanceConfirmedByCompanyId { get; set; }
    public DateTimeOffset? AcceptanceConfirmedAt { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public string Plan { get; set; } = "";
    public ICollection<InternshipWeeklyPlan> WeeklyPlans { get; set; } = new List<InternshipWeeklyPlan>();
    public ICollection<InternshipLogWeek> LogWeeks { get; set; } = new List<InternshipLogWeek>();
    public ICollection<InternshipPlacementEvent> Events { get; set; } = new List<InternshipPlacementEvent>();
}

public sealed class InternshipPlacementEvent
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public Guid? ActorId { get; set; }
    public AppUser? Actor { get; set; }
    public InternshipPlacementStatus? FromStatus { get; set; }
    public InternshipPlacementStatus ToStatus { get; set; }
    public required string Action { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class InternshipWeeklyPlan
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public int WeekNumber { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public required string Goal { get; set; }
    public required string Activities { get; set; }
    public required string ExpectedOutcome { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class InternshipLogWeek
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public int WeekNumber { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
}

public sealed class InternshipLog
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public DateOnly WorkDate { get; set; }
    public decimal WorkHours { get; set; }
    public string WorkDescription { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string Difficulty { get; set; } = "";
    public string TechnologiesUsed { get; set; } = "";
    public string EvidenceUrl { get; set; } = "";
    public bool IsAttendanceConfirmed { get; set; }
    public bool? WasAbsent { get; set; }
    public Guid? ConfirmedById { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public string Feedback { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<InternshipRecordComment> Comments { get; set; } = new List<InternshipRecordComment>();
}

public enum InternshipReportKind { Periodic = 0, Final = 1, CompanyEvaluation = 2 }

public sealed class InternshipReport
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public InternshipReportKind Kind { get; set; }
    public required string PeriodLabel { get; set; }
    public int VersionNumber { get; set; } = 1;
    public required string OriginalFileName { get; set; }
    public required string StoredFileName { get; set; }
    public string SlideOriginalFileName { get; set; } = "";
    public string SlideStoredFileName { get; set; } = "";
    public Guid SubmittedById { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public bool IsLate { get; set; }
    public string Feedback { get; set; } = "";
    public Guid? FeedbackById { get; set; }
    public DateTimeOffset? FeedbackAt { get; set; }
    public ICollection<InternshipRecordComment> Comments { get; set; } = new List<InternshipRecordComment>();
}

public enum InternshipEvaluatorKind { CompanyMentor = 0, FacultyAdvisor = 1, StudentCompanyReview = 2 }

public sealed class InternshipEvaluation
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public Guid EvaluatorId { get; set; }
    public InternshipEvaluatorKind Kind { get; set; }
    public string Comments { get; set; } = "";
    public decimal Score { get; set; }
    public Guid? RubricId { get; set; }
    public int? RubricVersion { get; set; }
    public bool? EmploymentOffer { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset EvaluatedAt { get; set; }
    public ICollection<InternshipEvaluationGrade> Grades { get; set; } = new List<InternshipEvaluationGrade>();
}

public sealed class InternshipMatchingRun
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid RunById { get; set; }
    public MatchingStrategy Strategy { get; set; }
    public string ParametersJson { get; set; } = "{}";
    public string Summary { get; set; } = "";
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<InternshipMatchingAssignment> Assignments { get; set; } = new List<InternshipMatchingAssignment>();
}

public sealed class InternshipMatchingAssignment
{
    public Guid Id { get; set; }
    public Guid MatchingRunId { get; set; }
    public InternshipMatchingRun MatchingRun { get; set; } = null!;
    public Guid StudentId { get; set; }
    public Guid OpportunityId { get; set; }
    public InternshipOpportunity Opportunity { get; set; } = null!;
    public int? PreferenceRank { get; set; }
    public bool StudentConfirmed { get; set; }
    public bool IsLocked { get; set; }
}

public sealed class InternshipEvaluationGrade
{
    public Guid Id { get; set; }
    public Guid EvaluationId { get; set; }
    public InternshipEvaluation Evaluation { get; set; } = null!;
    public Guid CriterionId { get; set; }
    public RubricCriterion Criterion { get; set; } = null!;
    public decimal Score { get; set; }
    public string Comment { get; set; } = "";
}

public sealed class StudentCompanyFeedback
{
    public Guid Id { get; set; }
    public Guid PlacementId { get; set; }
    public InternshipPlacement Placement { get; set; } = null!;
    public int RatingTrainingQuality { get; set; } = 5;
    public int RatingWorkingEnvironment { get; set; } = 5;
    public bool RecommendToNextCohorts { get; set; } = true;
    public string StudentFeedbackNote { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum SelfFoundStatus { Pending = 0, Approved = 1, Rejected = 2 }

public sealed class SelfFoundInternshipRequest
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public required string CompanyName { get; set; }
    public string CompanyTaxCode { get; set; } = "";
    public string CompanyAddress { get; set; } = "";
    public required string MentorContactName { get; set; }
    public required string MentorContactPhone { get; set; }
    public string MentorContactEmail { get; set; } = "";
    public string AcceptanceLetterUrl { get; set; } = "";
    public SelfFoundStatus Status { get; set; } = SelfFoundStatus.Pending;
    public string ReviewNote { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
