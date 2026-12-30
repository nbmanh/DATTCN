namespace ProjectHub.Web.Models.Entities;

public enum TopicStatus
{
    Draft = 0,
    Open = 1,
    Closed = 2,
    Rejected = 3,
    RevisionRequested = 4
}

public sealed class Topic
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public string Objectives { get; set; } = "";
    public string KnowledgeRequirements { get; set; } = "";
    public string Technologies { get; set; } = "";
    public string Field { get; set; } = "";
    public string? ReferenceStoredFileName { get; set; }
    public string? ProposalStoredFileName { get; set; }
    public string? ProposalOriginalFileName { get; set; }
    public string ReviewNote { get; set; } = "";
    public Guid? ProposedByStudentId { get; set; }
    public Guid LecturerId { get; set; }
    public AppUser Lecturer { get; set; } = null!;
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid? CourseClassId { get; set; }
    public CourseClass? CourseClass { get; set; }
    public int MaxTeams { get; set; } = 2;
    public int CurrentTeams { get; set; }
    public int MinMembersPerTeam { get; set; } = 1;
    public int MaxMembersPerTeam { get; set; } = 3;
    public bool IsTeamSizeFixed { get; set; } = false;
    public TopicStatus Status { get; set; } = TopicStatus.Draft;
    public bool IsArchivePublic { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public ICollection<Team> Teams { get; set; } = new List<Team>();
}
