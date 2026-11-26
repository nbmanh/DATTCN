namespace ProjectHub.Web.Models.Entities;

public sealed class GradeAppeal
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? EvaluationId { get; set; }
    public Evaluation? Evaluation { get; set; }
    public required string Reason { get; set; }
    public string ReviewNote { get; set; } = "";
    public string Status { get; set; } = "Đang chờ";
    public DateTimeOffset SubmittedAt { get; set; }
    public Guid? AssignedToId { get; set; }
    public AppUser? AssignedTo { get; set; }
    public DateTimeOffset? ResponseDueAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedById { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public ICollection<GradeAppealEvent> Events { get; set; } = new List<GradeAppealEvent>();
}

public sealed class GradeAppealEvent
{
    public Guid Id { get; set; }
    public Guid GradeAppealId { get; set; }
    public GradeAppeal GradeAppeal { get; set; } = null!;
    public Guid ActorId { get; set; }
    public AppUser Actor { get; set; } = null!;
    public required string Action { get; set; }
    public string? FromStatus { get; set; }
    public required string ToStatus { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
