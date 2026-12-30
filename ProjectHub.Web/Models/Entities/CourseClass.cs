namespace ProjectHub.Web.Models.Entities;

/// <summary>Lớp học phần thuộc một đợt/học phần, do một giảng viên hướng dẫn phụ trách.</summary>
public sealed class CourseClass
{
    public Guid Id { get; set; }
    public Guid SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;
    public required string Name { get; set; }
    public string? Code { get; set; }
    public Guid? LecturerId { get; set; }
    public AppUser? Lecturer { get; set; }
    public int MinTeamSize { get; set; } = 2;
    public int MaxTeamSize { get; set; } = 3;
    public bool IsTeamSizeFixed { get; set; } = false;
    public bool AllowSolo { get; set; } = false;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ICollection<SemesterStudentRecord> StudentRecords { get; set; } = new List<SemesterStudentRecord>();
    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
}
