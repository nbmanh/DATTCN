namespace ProjectHub.Web.Models.Entities;

public enum GuidanceMeetingStatus
{
    Proposed = 0,
    Confirmed = 1,
    NeedsReschedule = 2,
    LogSubmitted = 3,
    Completed = 4,
    Declined = 5,
    Cancelled = 6
}

public sealed class GuidanceMeeting
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid RequestedById { get; set; }
    public AppUser RequestedBy { get; set; } = null!;
    public Guid? ReviewedById { get; set; }
    public AppUser? ReviewedBy { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string Location { get; set; } = "";
    public required string Agenda { get; set; }
    public string MeetingNotes { get; set; } = "";
    public string NextSteps { get; set; } = "";
    public string ReviewNote { get; set; } = "";
    public GuidanceMeetingStatus Status { get; set; } = GuidanceMeetingStatus.Proposed;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public ICollection<GuidanceMeetingEvent> Events { get; set; } = new List<GuidanceMeetingEvent>();
}

public sealed class GuidanceMeetingEvent
{
    public Guid Id { get; set; }
    public Guid GuidanceMeetingId { get; set; }
    public GuidanceMeeting GuidanceMeeting { get; set; } = null!;
    public Guid ActorId { get; set; }
    public AppUser Actor { get; set; } = null!;
    public required string Action { get; set; }
    public GuidanceMeetingStatus? FromStatus { get; set; }
    public GuidanceMeetingStatus ToStatus { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
