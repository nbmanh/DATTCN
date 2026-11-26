using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed record SemesterRosterRow(string StudentCode, string FullName, string Major, string ClassName, decimal? Gpa, int? Credits);
public sealed record SemesterRosterPage(Guid SemesterId, string SemesterName, string CourseName, string CohortName, Guid? AcademicCohortId, bool IsWritable, IReadOnlyList<SemesterRosterRow> Students);
