using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class TeamFormViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn khóa/lớp môn.")]
    [Display(Name = "Khóa / lớp môn")]
    public Guid SemesterId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên nhóm.")]
    [Display(Name = "Tên nhóm")]
    [StringLength(150)]
    public string Name { get; set; } = "";
}

public sealed class LecturerTeamFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn khóa/lớp môn.")]
    public Guid SemesterId { get; set; }

    public Guid? TopicId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên nhóm.")]
    [Display(Name = "Tên nhóm")]
    [StringLength(150)]
    public string Name { get; set; } = "";

    public Guid StudentId { get; set; }
}

public sealed class JoinTeamViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mã mời.")]
    [Display(Name = "Mã mời nhóm")]
    [StringLength(12)]
    public string InviteCode { get; set; } = "";
}
