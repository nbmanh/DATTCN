namespace ProjectHub.Web.Models.Entities;

public enum WorkflowRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public sealed class WorkflowRequest
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid RequestedById { get; set; }
    public AppUser RequestedBy { get; set; } = null!;
    public Guid? CurrentTopicId { get; set; }
    public Topic? CurrentTopic { get; set; }
    public Guid RequestedTopicId { get; set; }
    public Topic RequestedTopic { get; set; } = null!;
    public required string Reason { get; set; }
    public WorkflowRequestStatus Status { get; set; } = WorkflowRequestStatus.Pending;
    public DateTimeOffset SubmittedAt { get; set; }
    public Guid? ReviewedById { get; set; }
    public AppUser? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string ReviewNote { get; set; } = "";
}
