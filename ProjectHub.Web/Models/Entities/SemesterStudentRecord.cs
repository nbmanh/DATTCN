namespace ProjectHub.Web.Models.Entities;

/// <summary>Class roster membership and the course-level individual score for one student.</summary>
public sealed class SemesterStudentRecord
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public Guid? CourseClassId { get; set; }
    public CourseClass? CourseClass { get; set; }
    public Guid? LecturerId { get; set; }
    public AppUser? Lecturer { get; set; }
    public decimal? Score { get; set; }
    public bool AllowSolo { get; set; } = false;
    public string Note { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
}
