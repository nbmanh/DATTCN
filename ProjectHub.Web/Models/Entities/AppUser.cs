using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace ProjectHub.Web.Models.Entities;

public sealed class AppUser : IdentityUser<Guid>
{
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public string Department { get; set; } = "";
    public string Biography { get; set; } = "";

    public StudentProfile? StudentProfile { get; set; }
    public LecturerProfile? LecturerProfile { get; set; }

    [NotMapped]
    public string? StudentCode { get => StudentProfile?.StudentCode; set { if (value is not null || StudentProfile is not null) EnsureStudentProfile().StudentCode = value; } }

    [NotMapped]
    public string? StaffCode { get => LecturerProfile?.StaffCode; set { if (value is not null || LecturerProfile is not null) EnsureLecturerProfile().StaffCode = value; } }

    [NotMapped]
    public string Major { get => StudentProfile?.Major ?? ""; set { if (!string.IsNullOrEmpty(value) || StudentProfile is not null) EnsureStudentProfile().Major = value; } }

    [NotMapped]
    public decimal? GPA { get => StudentProfile?.GPA; set { if (value.HasValue || StudentProfile is not null) EnsureStudentProfile().GPA = value; } }

    [NotMapped]
    public int? CompletedCredits { get => StudentProfile?.CompletedCredits; set { if (value.HasValue || StudentProfile is not null) EnsureStudentProfile().CompletedCredits = value; } }

    [NotMapped]
    public string Skills { get => StudentProfile?.Skills ?? ""; set { if (!string.IsNullOrEmpty(value) || StudentProfile is not null) EnsureStudentProfile().Skills = value; } }

    [NotMapped]
    public string Interests { get => StudentProfile?.Interests ?? ""; set { if (!string.IsNullOrEmpty(value) || StudentProfile is not null) EnsureStudentProfile().Interests = value; } }

    [NotMapped]
    public string ResearchAreas { get => LecturerProfile?.ResearchAreas ?? ""; set { if (!string.IsNullOrEmpty(value) || LecturerProfile is not null) EnsureLecturerProfile().ResearchAreas = value; } }

    [NotMapped]
    public string? CvStoredFileName { get => StudentProfile?.CvStoredFileName; set { if (value is not null || StudentProfile is not null) EnsureStudentProfile().CvStoredFileName = value; } }

    [NotMapped]
    public int? SupervisorCapacity { get => LecturerProfile?.SupervisorCapacity; set { if (value.HasValue || LecturerProfile is not null) EnsureLecturerProfile().SupervisorCapacity = value; } }

    public StudentProfile EnsureStudentProfile() => StudentProfile ??= new StudentProfile { UserId = Id };
    public LecturerProfile EnsureLecturerProfile() => LecturerProfile ??= new LecturerProfile { UserId = Id };
}

public sealed class StudentProfile
{
    public Guid UserId { get; set; }
    public string? StudentCode { get; set; }
    public string Major { get; set; } = "";
    public Guid? AcademicClassId { get; set; }
    public AcademicCatalogEntry? AcademicClass { get; set; }
    public decimal? GPA { get; set; }
    public int? CompletedCredits { get; set; }
    public string Skills { get; set; } = "";
    public string Interests { get; set; } = "";
    public string? CvStoredFileName { get; set; }
    public AppUser User { get; set; } = null!;
}

public sealed class LecturerProfile
{
    public Guid UserId { get; set; }
    public string? StaffCode { get; set; }
    public string ResearchAreas { get; set; } = "";
    public int? SupervisorCapacity { get; set; }
    public AppUser User { get; set; } = null!;
}

public sealed class AppRole : IdentityRole<Guid>
{
}
