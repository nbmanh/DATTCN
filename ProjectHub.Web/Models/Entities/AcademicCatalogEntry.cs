namespace ProjectHub.Web.Models.Entities;

public enum AcademicCatalogKind
{
    Department = 0,
    Major = 1,
    Course = 2,
    ResearchField = 3,
    Cohort = 4,
    AdministrativeClass = 5
}

public sealed class AcademicCatalogEntry
{
    public Guid Id { get; set; }
    public AcademicCatalogKind Kind { get; set; }
    public required string Name { get; set; }
    public string? Code { get; set; }
    public Guid? ParentId { get; set; }
    public AcademicCatalogEntry? Parent { get; set; }
    public ICollection<AcademicCatalogEntry> Children { get; set; } = new List<AcademicCatalogEntry>();
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}
