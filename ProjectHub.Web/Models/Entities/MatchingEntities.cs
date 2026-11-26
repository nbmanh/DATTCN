namespace ProjectHub.Web.Models.Entities;

public sealed class TopicPreference
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Guid StudentId { get; set; }
    public Guid TopicId { get; set; }
    public int Rank { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AdvisorStudentPreference
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Guid LecturerId { get; set; }
    public Guid StudentId { get; set; }
    public int Rank { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum MatchingStrategy { GaleShapleyStudentProposing = 0, SerialDictatorshipByGpa = 1, HungarianMaximumPreference = 2, GaleShapleyTopicProposing = 3 }

public sealed class MatchingRun
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Guid RunById { get; set; }
    public MatchingStrategy Strategy { get; set; }
    public string ParametersJson { get; set; } = "{}";
    public string Summary { get; set; } = "";
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<MatchingAssignment> Assignments { get; set; } = new List<MatchingAssignment>();
}

public sealed class MatchingAssignment
{
    public Guid Id { get; set; }
    public Guid MatchingRunId { get; set; }
    public MatchingRun MatchingRun { get; set; } = null!;
    public Guid StudentId { get; set; }
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public int? PreferenceRank { get; set; }
    public bool StudentConfirmed { get; set; }
    public bool IsLocked { get; set; }
}
