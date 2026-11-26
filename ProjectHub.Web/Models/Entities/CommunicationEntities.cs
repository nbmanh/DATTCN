namespace ProjectHub.Web.Models.Entities;

public sealed class Announcement
{
    public Guid Id { get; set; }
    public Guid AuthorId { get; set; }
    public Guid? SemesterId { get; set; }
    public Guid? TeamId { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class MessageThread
{
    public Guid Id { get; set; }
    public Guid? TeamId { get; set; }
    public Guid? PlacementId { get; set; }
    public Guid CreatedById { get; set; }
    public required string Subject { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<ThreadMessage> Messages { get; set; } = new List<ThreadMessage>();
}

public sealed class ThreadMessage
{
    public Guid Id { get; set; }
    public Guid ThreadId { get; set; }
    public MessageThread Thread { get; set; } = null!;
    public Guid SenderId { get; set; }
    public AppUser Sender { get; set; } = null!;
    public Guid? SubmissionId { get; set; }
    public string Body { get; set; } = "";
    public DateTimeOffset SentAt { get; set; }
}

public sealed class AppNotification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? SemesterId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string? Link { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset? EmailSentAt { get; set; }
}

public sealed class CalendarEvent
{
    public Guid Id { get; set; }
    public Guid CreatedById { get; set; }
    public Guid? SemesterId { get; set; }
    public Guid? TeamId { get; set; }
    public required string Title { get; set; }
    public string Location { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
}

public sealed class SubmissionComment
{
    public Guid Id { get; set; }
    public Guid SubmissionId { get; set; }
    public Submission Submission { get; set; } = null!;
    public Guid AuthorId { get; set; }
    public AppUser Author { get; set; } = null!;
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string Details { get; set; } = "";
    public string RemoteAddress { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
