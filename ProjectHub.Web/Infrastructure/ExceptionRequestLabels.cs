using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public static class ExceptionRequestLabels
{
    public static string Scope(ExceptionRequestScope scope) => scope switch
    {
        ExceptionRequestScope.Project => "Đồ án",
        ExceptionRequestScope.Internship => "Thực tập",
        _ => "Hồ sơ"
    };

    public static string Kind(ExceptionRequestKind kind) => kind switch
    {
        ExceptionRequestKind.None => "Chọn loại yêu cầu",
        ExceptionRequestKind.ChangeCompany => "Đổi đơn vị thực tập",
        ExceptionRequestKind.ChangeTeamOrMember => "Đổi nhóm hoặc thành viên",
        ExceptionRequestKind.ChangeAdvisor => "Đổi giảng viên hướng dẫn",
        ExceptionRequestKind.ExtendDeadline => "Xin gia hạn",
        ExceptionRequestKind.PauseParticipation => "Tạm dừng tham gia",
        ExceptionRequestKind.Withdraw => "Rút khỏi đợt",
        ExceptionRequestKind.Repeat => "Đăng ký làm lại",
        ExceptionRequestKind.UnassignedMatch => "Xin phương án khi chưa được ghép",
        ExceptionRequestKind.ChangeMentorOrPlan => "Đổi Mentor hoặc nội dung thực tập",
        _ => "Yêu cầu khác"
    };

    public static bool IsAllowed(ExceptionRequestScope scope, ExceptionRequestKind kind) => kind != ExceptionRequestKind.None && scope switch
    {
        ExceptionRequestScope.Project => kind is not (ExceptionRequestKind.ChangeCompany or ExceptionRequestKind.ChangeMentorOrPlan),
        ExceptionRequestScope.Internship => kind is not (ExceptionRequestKind.ChangeTeamOrMember or ExceptionRequestKind.UnassignedMatch),
        _ => false
    };
}
