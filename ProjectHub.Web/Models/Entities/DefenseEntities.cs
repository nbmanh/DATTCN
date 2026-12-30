namespace ProjectHub.Web.Models.Entities;

public sealed class DefenseSession
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Guid TeamId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string Room { get; set; } = "";
    public string CouncilCode { get; set; } = "";
    public Guid? ChairId { get; set; }
    public Guid? SecretaryId { get; set; }
    public string Minutes { get; set; } = "";
    public ICollection<DefenseCommitteeMember> Committee { get; set; } = new List<DefenseCommitteeMember>();
}

public enum CommitteeRole { Chair = 0, Secretary = 1, Member = 2 }

public sealed class DefenseCommitteeMember
{
    public Guid Id { get; set; }
    public Guid DefenseSessionId { get; set; }
    public DefenseSession DefenseSession { get; set; } = null!;
    public Guid LecturerId { get; set; }
    public AppUser Lecturer { get; set; } = null!;
    public CommitteeRole Role { get; set; }
}
