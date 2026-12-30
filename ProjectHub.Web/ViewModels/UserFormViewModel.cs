using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class UserFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [Display(Name = "Họ và tên")]
    [StringLength(150)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [Display(Name = "Tên đăng nhập")]
    [StringLength(50)]
    public string UserName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = "";

    [Display(Name = "Mã sinh viên")]
    [StringLength(30)]
    public string? StudentCode { get; set; }

    [Display(Name = "Mã cán bộ")]
    [StringLength(30)]
    public string? StaffCode { get; set; }
    public string Department { get; set; } = "";
    public string Major { get; set; } = "";
    public Guid? AcademicClassId { get; set; }
    [Range(0, 4)] public decimal? GPA { get; set; }
    [Range(0, 500)] public int? CompletedCredits { get; set; }

    [Display(Name = "Vai trò")]
    public List<string> Roles { get; set; } = [];

    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string? Password { get; set; }

    [Display(Name = "Đang hoạt động")]
    public bool IsActive { get; set; } = true;
}

public sealed record UserListItem(Guid Id, string FullName, string UserName, string Email, IReadOnlyList<string> Roles, bool IsActive, string? Code, string? Department = null);

public sealed record UserDirectoryViewModel(
    IReadOnlyList<UserListItem> Admins,
    IReadOnlyList<UserListItem> Students,
    IReadOnlyList<UserListItem> Lecturers,
    IReadOnlyList<UserListItem> Enterprises);
