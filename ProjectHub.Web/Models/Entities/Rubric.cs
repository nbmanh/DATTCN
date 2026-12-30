namespace ProjectHub.Web.Models.Entities;

public sealed class Rubric
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public int Version { get; set; } = 1;
    public RubricPurpose Purpose { get; set; } = RubricPurpose.Capstone;
    public bool IsPublished { get; set; }
    public ICollection<RubricCriterion> Criteria { get; set; } = new List<RubricCriterion>();
}

public enum RubricPurpose { Capstone = 0, InternshipCompany = 1, InternshipFaculty = 2 }

public sealed class RubricCriterion
{
    public Guid Id { get; set; }
    public Guid RubricId { get; set; }
    public Rubric Rubric { get; set; } = null!;
    public required string Name { get; set; }
    public string Description { get; set; } = "";
    public string LevelDescriptions { get; set; } = "";
    public decimal WeightPercentage { get; set; }
    public decimal MaxScore { get; set; } = 10;
    public ICollection<RubricCriterionLevel> Levels { get; set; } = new List<RubricCriterionLevel>();
}

public sealed class RubricCriterionLevel
{
    public Guid Id { get; set; }
    public Guid CriterionId { get; set; }
    public RubricCriterion Criterion { get; set; } = null!;
    public required string LevelName { get; set; }
    public decimal MinScore { get; set; }
    public decimal MaxScore { get; set; }
    public string Description { get; set; } = "";
}

public sealed class Evaluation
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid LecturerId { get; set; }
    public AppUser Lecturer { get; set; } = null!;
    public Guid? SubmissionId { get; set; }
    public Submission? Submission { get; set; }
    public EvaluationKind Kind { get; set; }
    public Guid RubricId { get; set; }
    public Rubric Rubric { get; set; } = null!;
    public int RubricVersion { get; set; }
    public DateTimeOffset EvaluatedAt { get; set; }
    public decimal TotalScore { get; set; }
    public bool IsPublished { get; set; }
    public ICollection<Grade> Grades { get; set; } = new List<Grade>();
}

public enum EvaluationKind
{
    Advisor = 0,
    Reviewer = 1,
    DefenseCommittee = 2
}

public sealed class ReviewerAssignment
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid ReviewerId { get; set; }
    public AppUser Reviewer { get; set; } = null!;
    public Guid AssignedById { get; set; }
    public AppUser AssignedBy { get; set; } = null!;
    public DateTimeOffset AssignedAt { get; set; }
}

public sealed class Grade
{
    public Guid Id { get; set; }
    public Guid EvaluationId { get; set; }
    public Evaluation Evaluation { get; set; } = null!;
    public Guid CriterionId { get; set; }
    public RubricCriterion Criterion { get; set; } = null!;
    public decimal Score { get; set; }
    public string Comment { get; set; } = "";
}
