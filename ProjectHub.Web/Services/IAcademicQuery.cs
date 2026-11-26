using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Services;

public interface IAcademicQuery
{
    Task<Semester?> GetActiveSemesterAsync(CancellationToken cancellationToken = default);
}

public sealed class AcademicQuery(AppDbContext db) : IAcademicQuery
{
    public Task<Semester?> GetActiveSemesterAsync(CancellationToken cancellationToken = default) =>
        db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.IsActive, cancellationToken);
}
