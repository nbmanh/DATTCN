using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class GuidanceMeetingFormViewModel
{
    [Required(ErrorMessage = "Chọn nhóm đồ án.")]
    public Guid TeamId { get; set; }

    [Required(ErrorMessage = "Chọn thời gian bắt đầu.")]
    public DateTimeOffset StartsAt { get; set; }

    [Required(ErrorMessage = "Chọn thời gian kết thúc.")]
    public DateTimeOffset EndsAt { get; set; }

    [StringLength(220, ErrorMessage = "Địa điểm không được quá 220 ký tự.")]
    public string Location { get; set; } = "";

    [Required(ErrorMessage = "Nhập nội dung cần trao đổi.")]
    [StringLength(1500, MinimumLength = 5, ErrorMessage = "Nội dung cần từ 5 đến 1.500 ký tự.")]
    public string Agenda { get; set; } = "";

    public IReadOnlyList<SelectListItem> Teams { get; set; } = [];
}

public sealed class GuidanceMeetingLogViewModel
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Nhập nội dung đã trao đổi.")]
    [StringLength(3000, MinimumLength = 5, ErrorMessage = "Nội dung cần từ 5 đến 3.000 ký tự.")]
    public string MeetingNotes { get; set; } = "";

    [StringLength(1500, ErrorMessage = "Việc cần làm tiếp theo không được quá 1.500 ký tự.")]
    public string NextSteps { get; set; } = "";
}

public sealed class RescheduleGuidanceMeetingViewModel
{
    [Required(ErrorMessage = "Chọn thời gian bắt đầu.")]
    public DateTimeOffset StartsAt { get; set; }

    [Required(ErrorMessage = "Chọn thời gian kết thúc.")]
    public DateTimeOffset EndsAt { get; set; }

    [StringLength(220, ErrorMessage = "Địa điểm không được quá 220 ký tự.")]
    public string Location { get; set; } = "";
}

public sealed class GuidanceMeetingDecisionViewModel
{
    public Guid Id { get; set; }
    public GuidanceMeetingStatus Status { get; set; }

    [Required(ErrorMessage = "Ghi phản hồi cho nhóm.")]
    [StringLength(1200, MinimumLength = 5, ErrorMessage = "Phản hồi cần từ 5 đến 1.200 ký tự.")]
    public string Note { get; set; } = "";
}

public sealed record GuidanceMeetingEventListItem(
    string Action, GuidanceMeetingStatus Status, string Note, DateTimeOffset CreatedAt, string ActorName);

public sealed record GuidanceMeetingListItem(
    Guid Id, Guid TeamId, string TeamName, string TopicName, string SemesterName,
    string RequestedBy, string LecturerName, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    string Location, string Agenda, string MeetingNotes, string NextSteps,
    string ReviewNote, GuidanceMeetingStatus Status, DateTimeOffset CreatedAt,
    IReadOnlyList<GuidanceMeetingEventListItem> Events, bool IsSemesterReadOnly = false);
