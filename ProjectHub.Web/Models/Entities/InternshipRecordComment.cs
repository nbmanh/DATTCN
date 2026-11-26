namespace ProjectHub.Web.Models.Entities;

public sealed class InternshipRecordComment
{
    public Guid Id { get; set; }
    public Guid? ReportId { get; set; }
    public InternshipReport? Report { get; set; }
    public Guid? LogId { get; set; }
    public InternshipLog? Log { get; set; }
    public Guid AuthorId { get; set; }
    public AppUser Author { get; set; } = null!;
    public required string Body { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
