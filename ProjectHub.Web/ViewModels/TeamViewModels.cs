using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.ViewModels;

public sealed class TeamFormViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn môn đồ án.")]
    [Display(Name = "Môn đồ án")]
    public Guid SemesterId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên nhóm.")]
    [Display(Name = "Tên nhóm")]
    [StringLength(150)]
    public string Name { get; set; } = "";
}

public sealed record StudentCourseTeamItem(
    Models.Entities.Semester Semester,
    Models.Entities.CourseClass? CourseClass,
    Models.Entities.AppUser? Lecturer,
    Models.Entities.Team? Team,
    bool CanManage,
    int MinTeamSize,
    int MaxTeamSize,
    bool IsTeamSizeFixed,
    bool AllowSolo)
{
    public bool IsGroupManaged => Semester.AllowsGroups();
    public bool IsOptionalFormat => IsGroupManaged && AllowSolo;

    public string ExecutionFormat => !IsGroupManaged
        ? "Cá nhân"
        : IsOptionalFormat ? "Tùy chọn (Cá nhân hoặc Nhóm)" : "Đồ án theo nhóm";

    public string? TeamSizeSpecification => !IsGroupManaged || IsOptionalFormat
        ? null
        : $"{MaxTeamSize} sinh viên/nhóm";
}

public sealed class StudentTeamsPageViewModel
{
    public Guid SelectedSemesterId { get; set; }
    public IReadOnlyList<StudentCourseTeamItem> CourseTeams { get; set; } = Array.Empty<StudentCourseTeamItem>();
    public StudentCourseTeamItem? SelectedCourse => CourseTeams.FirstOrDefault(x => x.Semester.Id == SelectedSemesterId) ?? CourseTeams.FirstOrDefault();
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
