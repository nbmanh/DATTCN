using System.ComponentModel.DataAnnotations.Schema;

namespace ProjectHub.Web.Models.Entities;

public sealed class Milestone
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid? CourseClassId { get; set; }
    public CourseClass? CourseClass { get; set; }
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public DateTimeOffset DueAt { get; set; }
    public int SortOrder { get; set; }
    public decimal? ProgressWeight { get; set; }
    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}

public sealed class Submission
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid MilestoneId { get; set; }
    public Milestone Milestone { get; set; } = null!;
    public Guid SubmittedById { get; set; }
    public AppUser SubmittedBy { get; set; } = null!;
    public required string OriginalFileName { get; set; }
    public required string StoredFileName { get; set; }
    public string RepositoryUrl { get; set; } = "";
    public string DriveUrl { get; set; } = "";
    public string DemoUrl { get; set; } = "";
    public int VersionNumber { get; set; } = 1;
    public SubmissionReviewStatus ReviewStatus { get; set; }
    public DateTimeOffset? EffectiveDeadlineAt { get; set; }
    public bool IsLate { get; set; }
    [NotMapped]
    public bool IsLateSubmitted { get => IsLate; set => IsLate = value; }
    public bool LateSubmissionAuthorized { get; set; }
    public decimal? SimilarityPercent { get; set; }
    public DateTimeOffset? PlagiarismCheckedAt { get; set; }
    public string PlagiarismProvider { get; set; } = "";
    public string Note { get; set; } = "";
    public string Feedback { get; set; } = "";
    public decimal? ProgressScore { get; set; }
    public DateTimeOffset? FeedbackAt { get; set; }
    public Guid? FeedbackById { get; set; }
    public AppUser? FeedbackBy { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public ICollection<SubmissionComment> Comments { get; set; } = new List<SubmissionComment>();
}

public enum SubmissionReviewStatus
{
    PendingReview = 0,
    Accepted = 1,
    RevisionRequested = 2
}

public sealed class SubmissionMakeupPermission
{
    public Guid Id { get; set; }
    public Guid MilestoneId { get; set; }
    public Milestone Milestone { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public Guid GrantedById { get; set; }
    public AppUser GrantedBy { get; set; } = null!;
    public DateTimeOffset OpensAt { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    public string Reason { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
