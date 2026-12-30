namespace ProjectHub.Web.Models.Entities;

public sealed class Semester
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string AcademicYear { get; set; }
    public Guid? AcademicPeriodId { get; set; }
    public AcademicPeriod? AcademicPeriod { get; set; }
    public string CourseName { get; set; } = "Đồ án chuyên ngành";
    public string CohortName { get; set; } = "Chưa phân lớp";
    public Guid? LecturerId { get; set; }
    public AppUser? Lecturer { get; set; }
    public DateTimeOffset RegistrationOpensAt { get; set; }
    public DateTimeOffset RegistrationClosesAt { get; set; }
    public bool IsActive { get; set; }
    public bool IsArchived { get; set; }
    public bool IsDeleted { get; set; }
    public SemesterKind Kind { get; set; } = SemesterKind.Capstone;
    public string Department { get; set; } = "";
    public string Major { get; set; } = "";
    public Guid? AcademicCohortId { get; set; }
    public AcademicCatalogEntry? AcademicCohort { get; set; }
    public Guid? AcademicCourseId { get; set; }
    public AcademicCatalogEntry? AcademicCourse { get; set; }
    public decimal? MinimumGpa { get; set; }
    public int? MinimumCredits { get; set; }
    public int RequiredInternshipWeeks { get; set; } = 12;
    public decimal? AdvisorGradeWeight { get; set; }
    public decimal? ReviewerGradeWeight { get; set; }
    public decimal? DefenseGradeWeight { get; set; }
    public decimal? InternshipCompanyGradeWeight { get; set; }
    public decimal? InternshipFacultyGradeWeight { get; set; }
    public decimal? PassingScore { get; set; }
    public string Prerequisites { get; set; } = "";
    public DateTimeOffset? InternshipProgressReportDueAt { get; set; }
    public DateTimeOffset? InternshipFinalReportDueAt { get; set; }
    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
    public ICollection<Milestone> Milestones { get; set; } = new List<Milestone>();
    public ICollection<CourseClass> CourseClasses { get; set; } = new List<CourseClass>();

    public bool MatchesStudentContext(string? studentDepartment, string? studentMajor, string? studentCohort)
    {
        if (!string.IsNullOrWhiteSpace(Department) && !string.IsNullOrWhiteSpace(studentDepartment)
            && !string.Equals(Department.Trim(), studentDepartment.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(Major) && !string.IsNullOrWhiteSpace(studentMajor)
            && !string.Equals(Major.Trim(), studentMajor.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(CohortName) && !string.IsNullOrWhiteSpace(studentCohort)
            && !CohortName.Contains(studentCohort.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }
}

public enum SemesterKind { Capstone = 0, Internship = 1 }
