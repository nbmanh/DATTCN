namespace ProjectHub.Web.ViewModels;
public sealed record SemesterReportViewModel(Guid Id, string Name, string Kind, string AcademicYear, int Students, int Topics, int AssignedStudents, int PendingSubmissions, int LateSubmissions, int InternshipPlacements, decimal? AverageScore, int FinalizedGrades, decimal? PassRatePercent, decimal? PassingScore);
public sealed record YearComparisonViewModel(string AcademicYear, int Semesters, int Students, int AssignedStudents, decimal AssignedRate, decimal? AverageScore, decimal? PassRatePercent, int InternshipPlacements);
public sealed record SemesterScoreSummary(decimal? AverageScore, int FinalizedGrades, decimal? PassRatePercent);
public sealed record CompanyInternshipStats(string Company, int Placements, decimal? AverageStudentSatisfaction, int EmploymentOffers, decimal? OfferRatePercent);
public sealed record LecturerWorkloadStats(string Lecturer, int CapstoneTeams, int CapstoneStudents, int InternshipStudents, int ReviewerAssignments);
