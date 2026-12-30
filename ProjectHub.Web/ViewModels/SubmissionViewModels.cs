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

    [Display(Name = "Liên kết mã nguồn")]
    [StringLength(1000)]
    public string RepositoryUrl { get; set; } = "";

    [Display(Name = "Liên kết Google Drive")]
    [StringLength(1000)]
    public string DriveUrl { get; set; } = "";

    [Display(Name = "Liên kết video demo")]
    [StringLength(1000)]
    public string DemoUrl { get; set; } = "";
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

public sealed record LecturerProgressMatrix(
    string SemesterName,
    IReadOnlyList<LecturerProgressMilestone> Milestones,
    IReadOnlyList<LecturerProgressRow> Rows);

public sealed record LecturerProgressMilestone(Guid Id, string Title, decimal Weight);

public sealed record LecturerProgressRow(
    string TeamName,
    string TopicTitle,
    string StudentNames,
    decimal CompletionPercent,
    IReadOnlyList<LecturerProgressCell> Cells);

public sealed record LecturerProgressCell(string Status, string? Label, Guid? SubmissionId);
