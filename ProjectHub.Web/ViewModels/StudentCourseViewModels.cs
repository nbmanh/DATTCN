using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed record StudentCourseWorkspaceItem(
    Guid SemesterId,
    Guid? AcademicPeriodId,
    string PeriodName,
    string AcademicYear,
    string CourseName,
    string CohortName,
    string Major,
    string LecturerName,
    SemesterKind Kind,
    bool IsActive,
    bool IsArchived,
    string? TeamName,
    string? TopicTitle,
    int TeamMemberCount);
