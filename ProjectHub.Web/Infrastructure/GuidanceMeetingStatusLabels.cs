using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public static class GuidanceMeetingStatusLabels
{
    public static string Get(GuidanceMeetingStatus status) => status switch
    {
        GuidanceMeetingStatus.Proposed => "Chờ giảng viên xác nhận",
        GuidanceMeetingStatus.Confirmed => "Đã xác nhận lịch",
        GuidanceMeetingStatus.NeedsReschedule => "Cần chọn lịch khác",
        GuidanceMeetingStatus.LogSubmitted => "Chờ xác nhận nhật ký",
        GuidanceMeetingStatus.Completed => "Đã xác nhận buổi hướng dẫn",
        GuidanceMeetingStatus.Declined => "Không sắp xếp được",
        GuidanceMeetingStatus.Cancelled => "Đã hủy",
        _ => "Đang xử lý"
    };
}
