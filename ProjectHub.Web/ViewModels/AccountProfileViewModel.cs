using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class AccountProfileViewModel
{
    public string UserName { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [EmailAddress] public string? Email { get; set; }
    [Phone] public string? PhoneNumber { get; set; }
    public string? StudentCode { get; set; }
    public string? StaffCode { get; set; }
    public string Department { get; set; } = "";
    public string Major { get; set; } = "";
    [Range(0, 4)] public decimal? GPA { get; set; }
    public string Skills { get; set; } = "";
    public string Interests { get; set; } = "";
    public string ResearchAreas { get; set; } = "";
    public string Biography { get; set; } = "";
    [Range(0, 100)] public int? SupervisorCapacity { get; set; }
    public bool HasCv { get; set; }
    [DataType(DataType.Password)] public string CurrentPassword { get; set; } = "";
    [DataType(DataType.Password), StringLength(100, MinimumLength = 10)] public string NewPassword { get; set; } = "";
}
