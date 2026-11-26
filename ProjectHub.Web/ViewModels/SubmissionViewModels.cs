using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class SubmissionCreateViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn mốc nộp bài.")]
    [Display(Name = "Mốc nộp bài")]
    public Guid MilestoneId { get; set; }

    [Display(Name = "Ghi chú")]
    [StringLength(500)]
    public string Note { get; set; } = "";
}

public sealed record StudentMilestoneStatus(
    Guid MilestoneId,
    string Title,
    DateTimeOffset DueAt,
    int? LatestVersion,
    bool IsLate,
    bool HasFeedback,
    bool CanSubmit,
    string Status);

public sealed record LecturerSubmissionTask(
    string TeamName,
    string TopicTitle,
    string MilestoneTitle,
    DateTimeOffset DueAt,
    bool IsOverdue,
    string StudentNames);
