using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class RubricFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên rubric.")]
    [Display(Name = "Tên rubric")]
    [StringLength(150)]
    public string Name { get; set; } = "";

    [Display(Name = "Công bố")]
    public bool IsPublished { get; set; }
    [Display(Name = "Dùng cho")]
    public RubricPurpose Purpose { get; set; } = RubricPurpose.Capstone;

    public List<RubricCriterionInput> Criteria { get; set; } =
    [
        new() { Name = "Kỷ luật / Chuyên cần / Thái độ", Description = "Đánh giá nề nếp, chuyên cần và thái độ làm việc.", WeightPercentage = 20, MaxScore = 10 },
        new() { Name = "Năng lực chuyên môn / Kỹ năng thực hành", Description = "Đánh giá kiến thức chuyên môn và khả năng vận dụng.", WeightPercentage = 40, MaxScore = 10 },
        new() { Name = "Kết quả báo cáo / Đồ án hoàn thiện", Description = "Đánh giá chất lượng và mức độ hoàn thiện sản phẩm.", WeightPercentage = 40, MaxScore = 10 }
    ];
}

public sealed class RubricCriterionInput
{
    [Required]
    [Display(Name = "Tên tiêu chí")]
    [StringLength(180)]
    public string Name { get; set; } = "";

    [StringLength(1000)] public string Description { get; set; } = "";
    [StringLength(2000)] public string LevelDescriptions { get; set; } = "";

    [Range(0.01, 100)]
    [Display(Name = "Trọng số (%)")]
    public decimal WeightPercentage { get; set; }

    [Range(0.5, 10)]
    [Display(Name = "Điểm tối đa")]
    public decimal MaxScore { get; set; } = 10;
}
