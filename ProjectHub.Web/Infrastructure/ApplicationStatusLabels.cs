using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public static class ApplicationStatusLabels
{
    public static string Status(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => "Đang chờ",
        ApplicationStatus.Interview => "Mời phỏng vấn",
        ApplicationStatus.Accepted => "Đã nhận",
        ApplicationStatus.Rejected => "Từ chối",
        ApplicationStatus.Withdrawn => "Đã rút",
        _ => "Chưa xác định"
    };
}
