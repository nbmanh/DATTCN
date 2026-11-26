using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;
using ProjectHub.Web.Services;

namespace ProjectHub.Web.Controllers;

public sealed class AuthController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager, SmtpEmailSender emailSender) : Controller
{
    private const string SchoolEmailDomain = "vinhuni.edu.vn";

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(model);

        var user = await userManager.FindByNameAsync(model.UserName)
            ?? await userManager.FindByEmailAsync(model.UserName);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không đúng.");
            return View(model);
        }
        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản đã bị tạm ngưng. Vui lòng liên hệ giáo vụ.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "Tài khoản tạm khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau 10 phút.");
        else
            ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không đúng.");
        return View(model);
    }

    [AllowAnonymous]
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult GoogleLogin(string? returnUrl = null)
    {
        var destination = Url.Action(nameof(GoogleCallback), "Auth", new { returnUrl });
        var properties = signInManager.ConfigureExternalAuthenticationProperties("Google", destination!);
        return Challenge(properties, "Google");
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GoogleCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (!string.IsNullOrWhiteSpace(remoteError))
        {
            TempData["Error"] = "Đăng nhập Google chưa hoàn tất. Hãy thử lại.";
            return RedirectToAction(nameof(Login));
        }

        var info = await signInManager.GetExternalLoginInfoAsync();
        var email = info?.Principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value?.Trim();
        var emailVerified = info?.Principal.FindFirst("email_verified")?.Value;
        if (info is null || string.IsNullOrWhiteSpace(email)
            || !string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase)
            || !email.EndsWith("@" + SchoolEmailDomain, StringComparison.OrdinalIgnoreCase))
        {
            await signInManager.SignOutAsync();
            TempData["Error"] = $"Chỉ chấp nhận tài khoản Google đã xác minh có email @{SchoolEmailDomain}.";
            return RedirectToAction(nameof(Login));
        }

        var user = await userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            ?? await userManager.FindByEmailAsync(email);
        if (user is null || !user.IsActive
            || !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            await signInManager.SignOutAsync();
            TempData["Error"] = "Email trường chưa được cấp tài khoản ProjectHub hoặc tài khoản đã tạm ngưng. Liên hệ Phòng đào tạo.";
            return RedirectToAction(nameof(Login));
        }

        var linkedLogins = await userManager.GetLoginsAsync(user);
        if (!linkedLogins.Any(login => login.LoginProvider == info.LoginProvider && login.ProviderKey == info.ProviderKey))
        {
            var linkResult = await userManager.AddLoginAsync(user, info);
            if (!linkResult.Succeeded)
            {
                TempData["Error"] = "Không thể liên kết tài khoản Google với hồ sơ ProjectHub.";
                return RedirectToAction(nameof(Login));
            }
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [AllowAnonymous]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && user.IsActive)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var link = Url.Action(nameof(ResetPassword), "Auth", new { email = user.Email, code = token }, Request.Scheme);
            if (!string.IsNullOrWhiteSpace(link)) await emailSender.SendAsync(user.Email!, "Đặt lại mật khẩu ProjectHub", $"Mở liên kết dưới đây để đặt lại mật khẩu:\n{link}", ct);
        }
        TempData["Status"] = "Nếu email khớp tài khoản, hướng dẫn sẽ được gửi khi hệ thống bật email.";
        return RedirectToAction(nameof(ForgotPassword));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ResetPassword(string? email, string? code)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code)) return BadRequest();
        return View(new ResetPasswordViewModel { Email = email, Code = code });
    }

    [AllowAnonymous]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null) { TempData["Error"] = "Liên kết đặt lại không hợp lệ hoặc đã hết hạn."; return RedirectToAction(nameof(ForgotPassword)); }
        var result = await userManager.ResetPasswordAsync(user, model.Code, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        TempData["Status"] = "Đã đổi mật khẩu. Bạn có thể đăng nhập bằng mật khẩu mới.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
