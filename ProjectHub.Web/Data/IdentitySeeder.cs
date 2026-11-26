using Microsoft.AspNetCore.Identity;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Data;

public static class IdentitySeeder
{
    private static readonly string[] Roles = ["Admin", "TrainingManager", "DepartmentHead", "Lecturer", "Student", "EnterpriseMentor"];

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();

        foreach (var roleName in Roles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new AppRole { Id = Guid.NewGuid(), Name = roleName });
        }

        var username = configuration["BootstrapAdmin:UserName"];
        var password = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return;

        if (await userManager.FindByNameAsync(username) is not null)
            return;

        var admin = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = username,
            Email = configuration["BootstrapAdmin:Email"] ?? $"{username}@localhost",
            FullName = configuration["BootstrapAdmin:FullName"] ?? "Quản trị viên",
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(admin, password);
        if (!result.Succeeded)
            throw new InvalidOperationException("Không thể tạo tài khoản Admin ban đầu: " +
                string.Join("; ", result.Errors.Select(error => error.Description)));

        await userManager.AddToRoleAsync(admin, "Admin");
    }
}
