namespace ProjectHub.Web.Models.Entities;

public enum TeamFormationMode
{
    Legacy = 0,
    StudentSelected = 1,
    LecturerManual = 2,
    LecturerRandom = 3
}

public sealed class Team
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string InviteCode { get; set; }
    public Guid? TopicId { get; set; }
    public Topic? Topic { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid LeaderId { get; set; }
    public AppUser Leader { get; set; } = null!;
    public TeamFormationMode FormationMode { get; set; } = TeamFormationMode.StudentSelected;
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();
    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
    public ReviewerAssignment? ReviewerAssignment { get; set; }
    public DefenseSession? DefenseSession { get; set; }
}

public sealed class TeamMember
{
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public Guid SemesterId { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
}
