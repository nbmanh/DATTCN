using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed record SemesterRosterRow(
    Guid StudentId,
    string StudentCode,
    string FullName,
    string Major,
    string ClassName,
    Guid? CourseClassId,
    string? CourseClassName,
    decimal? Gpa,
    int? Credits,
    Guid? LecturerId,
    string? LecturerName);

public sealed record SemesterCourseClassRow(
    Guid Id,
    string Name,
    string? Code,
    int StudentCount,
    Guid? LecturerId,
    string? LecturerName,
    int MaxTeamSize = 3);

public sealed record SemesterRosterPage(
    Guid SemesterId,
    string SemesterName,
    string CourseName,
    string CohortName,
    Guid? AcademicCohortId,
    bool IsWritable,
    IReadOnlyList<SemesterCourseClassRow> CourseClasses,
    IReadOnlyList<SemesterRosterRow> Students);
