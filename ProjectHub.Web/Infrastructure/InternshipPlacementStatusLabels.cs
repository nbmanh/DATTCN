using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public static class InternshipPlacementStatusLabels
{
    public static string Status(InternshipPlacementStatus status) => status switch
    {
        InternshipPlacementStatus.Pending => "Chờ khoa duyệt",
        InternshipPlacementStatus.NeedsSupplement => "Cần bổ sung",
        InternshipPlacementStatus.Approved => "Đã duyệt",
        InternshipPlacementStatus.Rejected => "Từ chối",
        _ => "Chưa xác định"
    };
}
