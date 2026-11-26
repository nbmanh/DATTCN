using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class ForgotPasswordViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
}

public sealed class ResetPasswordViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Code { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 10)] public string Password { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(Password))] public string ConfirmPassword { get; set; } = "";
}
