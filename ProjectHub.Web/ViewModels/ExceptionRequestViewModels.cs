using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class CreateExceptionRequestViewModel
{
    [Required(ErrorMessage = "Chọn hồ sơ."), StringLength(80, ErrorMessage = "Hồ sơ không hợp lệ.")]
    public string ContextKey { get; set; } = "";

    [EnumDataType(typeof(ExceptionRequestKind), ErrorMessage = "Loại yêu cầu không hợp lệ.")]
    public ExceptionRequestKind Kind { get; set; }

    [Required(ErrorMessage = "Nhập nội dung đề nghị."), StringLength(1200, MinimumLength = 5, ErrorMessage = "Nội dung đề nghị cần từ 5 đến 1200 ký tự.")]
    public string DesiredChange { get; set; } = "";

    [Required(ErrorMessage = "Nhập lý do."), StringLength(1200, MinimumLength = 10, ErrorMessage = "Lý do cần từ 10 đến 1200 ký tự.")]
    public string Reason { get; set; } = "";
}

public sealed record ExceptionRequestEventListItem(
    string Action,
    ExceptionRequestStatus ToStatus,
    string Note,
    DateTimeOffset CreatedAt,
    string ActorName);

public sealed record StudentExceptionRequestListItem(
    Guid Id,
    string ScopeName,
    string KindName,
    string ContextName,
    string SemesterName,
    string DesiredChange,
    string Reason,
    ExceptionRequestStatus Status,
    DateTimeOffset SubmittedAt,
    string? AssignedToName,
    DateTimeOffset? ResponseDueAt,
    string ReviewNote,
    IReadOnlyList<ExceptionRequestEventListItem> Events,
    bool IsSemesterWritable = false);

public sealed class AssignExceptionRequestViewModel
{
    [Required(ErrorMessage = "Chọn người xử lý.")]
    public Guid AssignedToId { get; set; }

    [Required(ErrorMessage = "Chọn hạn phản hồi.")]
    public DateTimeOffset ResponseDueAt { get; set; }
}

public sealed record AdminExceptionRequestListItem(
    Guid Id,
    string ScopeName,
    string KindName,
    string ContextName,
    string SemesterName,
    string StudentName,
    string DesiredChange,
    string Reason,
    ExceptionRequestStatus Status,
    DateTimeOffset SubmittedAt,
    Guid? AssignedToId,
    string? AssignedToName,
    DateTimeOffset? ResponseDueAt,
    string ReviewNote,
    IReadOnlyList<ExceptionRequestEventListItem> Events,
    bool IsSemesterWritable = false);

public sealed class ReviewExceptionRequestViewModel
{
    [Required(ErrorMessage = "Chọn quyết định xử lý.")]
    public ExceptionRequestStatus Status { get; set; }

    [Required(ErrorMessage = "Ghi kết quả xử lý."), StringLength(1200, MinimumLength = 5, ErrorMessage = "Kết quả xử lý cần từ 5 đến 1200 ký tự.")]
    public string ReviewNote { get; set; } = "";

    public DateTimeOffset? ResponseDueAt { get; set; }
}

public sealed class SupplementExceptionRequestViewModel
{
    [Required(ErrorMessage = "Nhập thông tin cần bổ sung."), StringLength(1200, MinimumLength = 5, ErrorMessage = "Thông tin bổ sung cần từ 5 đến 1200 ký tự.")]
    public string Note { get; set; } = "";
}
