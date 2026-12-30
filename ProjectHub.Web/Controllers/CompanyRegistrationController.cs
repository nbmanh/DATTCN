using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Controllers;

public sealed class CompanyRegistrationController(UserManager<AppUser> users, ProjectHub.Web.Data.AppDbContext db) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register() => View(new CompanyRegistrationViewModel());

    [AllowAnonymous]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(CompanyRegistrationViewModel input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(input);
        if (await users.FindByEmailAsync(input.Email) is not null) { ModelState.AddModelError(nameof(input.Email), "Email này đã đăng ký."); return View(input); }
        var user = new AppUser { Id = Guid.NewGuid(), UserName = input.Email, Email = input.Email, FullName = input.ContactName, PhoneNumber = input.Phone, EmailConfirmed = false };
        var result = await users.CreateAsync(user, input.Password);
        if (!result.Succeeded) { foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description); return View(input); }
        await users.AddToRoleAsync(user, "EnterpriseMentor");
        db.Companies.Add(new Company { Id = Guid.NewGuid(), Name = input.Name.Trim(), TaxCode = input.TaxCode.Trim(), Industry = input.Industry.Trim(), Address = input.Address.Trim(), ContactName = input.ContactName.Trim(), ContactEmail = input.Email.Trim(), ContactPhone = input.Phone.Trim(), AccountUserId = user.Id, CreatedAt = DateTimeOffset.UtcNow, IsApproved = false });
        await db.SaveChangesAsync(ct);
        return View("Pending");
    }
}
