using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Admin.Controllers;

public abstract class DepartmentScopedAdminController(UserManager<AppUser> users) : Controller
{
    private const string UnassignedDepartment = "\0";

    protected async Task<string?> DepartmentScopeAsync()
    {
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager") || !User.IsInRole("DepartmentHead"))
            return null;

        var user = await users.GetUserAsync(User);
        var department = user?.Department.Trim();
        return string.IsNullOrWhiteSpace(department) ? UnassignedDepartment : department;
    }

    protected IQueryable<Semester> ApplyDepartmentScope(IQueryable<Semester> semesters, string? department) =>
        department is null ? semesters : semesters.Where(item => item.Department == department);

    protected async Task<bool> CanAccessSemesterAsync(AppDbContext db, Guid semesterId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        return department is null || await db.Semesters.AnyAsync(item => item.Id == semesterId && item.Department == department, ct);
    }

    protected async Task<bool> CanAccessTeamAsync(AppDbContext db, Guid teamId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        return department is null || await db.Teams.AnyAsync(item => item.Id == teamId && item.Semester.Department == department, ct);
    }

    protected async Task<bool> CanAccessPlacementAsync(AppDbContext db, Guid placementId, CancellationToken ct)
    {
        var department = await DepartmentScopeAsync();
        return department is null || await db.InternshipPlacements.AnyAsync(item => item.Id == placementId && item.Semester.Department == department, ct);
    }
}
