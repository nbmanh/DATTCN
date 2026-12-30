using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Services;

public sealed class SemesterEligibilityService(AppDbContext db)
{
    public async Task<bool> IsEligibleAsync(Guid studentId, Semester semester, CancellationToken ct)
    {
        var student = await db.Users.AsNoTracking().Where(item => item.Id == studentId)
            .Select(item => new
            {
                item.IsActive,
                item.Department,
                Major = item.StudentProfile == null ? "" : item.StudentProfile.Major,
                GPA = item.StudentProfile == null ? (decimal?)null : item.StudentProfile.GPA,
                CompletedCredits = item.StudentProfile == null ? (int?)null : item.StudentProfile.CompletedCredits
            })
            .FirstOrDefaultAsync(ct);
        if (student is null || !student.IsActive
            || semester.MinimumGpa.HasValue && (!student.GPA.HasValue || student.GPA.Value < semester.MinimumGpa.Value)
            || semester.MinimumCredits.HasValue && (!student.CompletedCredits.HasValue || student.CompletedCredits.Value < semester.MinimumCredits.Value)
            || !string.IsNullOrWhiteSpace(semester.Department)
                && !string.Equals(student.Department?.Trim(), semester.Department.Trim(), StringComparison.OrdinalIgnoreCase)
            || !semester.AllowsGroups() && !string.IsNullOrWhiteSpace(semester.Major)
                && !string.Equals(student.Major?.Trim(), semester.Major.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        if (!semester.AllowsGroups() && semester.AcademicCohortId.HasValue)
        {
            var classId = await db.StudentProfiles.AsNoTracking().Where(profile => profile.UserId == studentId)
                .Select(profile => profile.AcademicClassId).FirstOrDefaultAsync(ct);
            var eligibleClassIds = await EligibleClassIdsAsync(semester, ct);
            if (!classId.HasValue || eligibleClassIds is null || !eligibleClassIds.Contains(classId.Value))
                return false;
        }

        return await db.SemesterStudentRecords.AnyAsync(item => item.SemesterId == semester.Id && item.StudentId == studentId, ct);
    }

    public async Task<HashSet<Guid>?> EligibleClassIdsAsync(Semester semester, CancellationToken ct)
    {
        if (!semester.AcademicCohortId.HasValue) return null;
        return await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive
                && item.ParentId == semester.AcademicCohortId.Value)
            .Select(item => item.Id).ToHashSetAsync(ct);
    }
}
