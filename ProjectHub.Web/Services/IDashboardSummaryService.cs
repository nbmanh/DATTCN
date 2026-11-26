using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public interface IDashboardSummaryService
{
    Task<AdminDashboardViewModel> GetAdminSummaryAsync(string? department = null, CancellationToken cancellationToken = default);
    Task<LecturerDashboardViewModel> GetLecturerSummaryAsync(Guid lecturerId, CancellationToken cancellationToken = default);
    Task<StudentDashboardViewModel> GetStudentSummaryAsync(Guid studentId, CancellationToken cancellationToken = default);
}
