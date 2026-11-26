namespace ProjectHub.Web.Models.Entities;

public sealed class SemesterLecturerCapacity
{
    public Guid SemesterId { get; set; }
    public Guid LecturerId { get; set; }
    public int AdvisorCapacity { get; set; }
}
