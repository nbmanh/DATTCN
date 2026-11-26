namespace ProjectHub.Web.Models.Entities;

public enum ExceptionRequestScope { Project = 0, Internship = 1 }

public enum ExceptionRequestKind
{
    None = 0,
    ChangeCompany = 1,
    ChangeTeamOrMember = 2,
    ChangeAdvisor = 3,
    ExtendDeadline = 4,
    PauseParticipation = 5,
    Withdraw = 6,
    Repeat = 7,
    UnassignedMatch = 8,
    Other = 9,
    ChangeMentorOrPlan = 10
}

public enum ExceptionRequestStatus { Pending = 0, Approved = 1, Rejected = 2, NeedsSupplement = 3, Completed = 4 }

public sealed class ExceptionRequest
{
    public Guid Id { get; set; }
    public ExceptionRequestScope Scope { get; set; }
    public ExceptionRequestKind Kind { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid? TeamId { get; set; }
    public Team? Team { get; set; }
    public Guid? PlacementId { get; set; }
    public InternshipPlacement? Placement { get; set; }
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public required string DesiredChange { get; set; }
    public required string Reason { get; set; }
    public ExceptionRequestStatus Status { get; set; } = ExceptionRequestStatus.Pending;
    public DateTimeOffset SubmittedAt { get; set; }
    public Guid? AssignedToId { get; set; }
    public AppUser? AssignedTo { get; set; }
    public DateTimeOffset? ResponseDueAt { get; set; }
    public Guid? ReviewedById { get; set; }
    public AppUser? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string ReviewNote { get; set; } = "";
    public byte[] RowVersion { get; set; } = [];
    public ICollection<ExceptionRequestEvent> Events { get; set; } = new List<ExceptionRequestEvent>();
}

public sealed class ExceptionRequestEvent
{
    public Guid Id { get; set; }
    public Guid ExceptionRequestId { get; set; }
    public ExceptionRequest ExceptionRequest { get; set; } = null!;
    public Guid? ActorId { get; set; }
    public AppUser? Actor { get; set; }
    public string Action { get; set; } = "";
    public ExceptionRequestStatus? FromStatus { get; set; }
    public ExceptionRequestStatus ToStatus { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
