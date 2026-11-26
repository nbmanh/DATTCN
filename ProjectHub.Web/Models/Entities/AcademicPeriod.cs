namespace ProjectHub.Web.Models.Entities;

public sealed class AcademicPeriod
{
    public Guid Id { get; set; }
    public required string AcademicYear { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Semester> Semesters { get; set; } = new List<Semester>();
}
