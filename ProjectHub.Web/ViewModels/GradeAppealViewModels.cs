using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class AssignGradeAppealViewModel
{
    public Guid Id { get; set; }
    public Guid AssignedToId { get; set; }
    public DateTimeOffset ResponseDueAt { get; set; }
}

public sealed class ReviewGradeAppealViewModel
{
    public Guid Id { get; set; }
    public string Status { get; set; } = "";

    [Required(ErrorMessage = "Ghi kết quả xử lý phúc khảo.")]
    [StringLength(1200, MinimumLength = 5, ErrorMessage = "Kết quả cần từ 5 đến 1.200 ký tự.")]
    public string Note { get; set; } = "";
}
