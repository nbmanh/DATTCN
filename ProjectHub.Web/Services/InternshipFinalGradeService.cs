using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class InternshipFinalGradeService(AppDbContext db)
{
    public async Task<IReadOnlyList<InternshipFinalGradeRow>> GetForSemesterAsync(Guid semesterId, CancellationToken ct, Guid? courseClassId = null)
    {
        var semester = await db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == semesterId && item.Kind == SemesterKind.Internship, ct);
        if (semester is null) return [];

        var studentIds = courseClassId.HasValue
            ? await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId && item.CourseClassId == courseClassId.Value).Select(item => item.StudentId).ToListAsync(ct)
            : null;
        var placements = await db.InternshipPlacements.AsNoTracking()
            .Include(item => item.Student)
                .ThenInclude(student => student.StudentProfile)
            .Include(item => item.Company)
            .Include(item => item.Opportunity)
            .Include(item => item.FacultyAdvisor)
            .Where(item => item.SemesterId == semesterId && item.IsApproved
                && (studentIds == null || studentIds.Contains(item.StudentId)))
            .OrderBy(item => item.Student.StudentProfile == null ? null : item.Student.StudentProfile.StudentCode)
            .ThenBy(item => item.Student.FullName)
            .ToListAsync(ct);
        var placementIds = placements.Select(item => item.Id).ToArray();
        var evaluations = placementIds.Length == 0
            ? []
            : await db.InternshipEvaluations.AsNoTracking()
                .Where(item => placementIds.Contains(item.PlacementId) && item.IsPublished
                    && item.Kind != InternshipEvaluatorKind.StudentCompanyReview)
                .ToListAsync(ct);
        var scores = evaluations.GroupBy(item => (item.PlacementId, item.Kind))
            .ToDictionary(group => group.Key, group => (decimal?)decimal.Round(group.Average(item => item.Score), 2));

        var classByStudent = courseClassId.HasValue
            ? await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId && item.CourseClassId == courseClassId.Value)
                .Include(item => item.CourseClass).ToDictionaryAsync(item => item.StudentId, item => item.CourseClass, ct)
            : new Dictionary<Guid, CourseClass?>();
        return placements.Select(placement => BuildRow(placement, semester, scores,
            classByStudent.GetValueOrDefault(placement.StudentId))).ToList();
    }

    public async Task<InternshipFinalGradeRow?> GetForPlacementAsync(Guid placementId, CancellationToken ct)
    {
        var semesterId = await db.InternshipPlacements.AsNoTracking()
            .Where(item => item.Id == placementId && item.IsApproved)
            .Select(item => (Guid?)item.SemesterId)
            .FirstOrDefaultAsync(ct);
        if (semesterId is null) return null;
        var rows = await GetForSemesterAsync(semesterId.Value, ct);
        return rows.FirstOrDefault(item => item.PlacementId == placementId);
    }

    private static InternshipFinalGradeRow BuildRow(InternshipPlacement placement, Semester semester,
        IReadOnlyDictionary<(Guid PlacementId, InternshipEvaluatorKind Kind), decimal?> scores, CourseClass? courseClass)
    {
        scores.TryGetValue((placement.Id, InternshipEvaluatorKind.CompanyMentor), out var companyScore);
        scores.TryGetValue((placement.Id, InternshipEvaluatorKind.FacultyAdvisor), out var facultyScore);

        decimal? finalScore = null;
        var status = "Đã tổng hợp";
        var companyWeight = semester.InternshipCompanyGradeWeight;
        var facultyWeight = semester.InternshipFacultyGradeWeight;
        if (!companyWeight.HasValue || !facultyWeight.HasValue)
        {
            status = "Chưa cấu hình tỷ trọng";
        }
        else
        {
            var missing = new List<string>();
            if (companyWeight.Value > 0 && !companyScore.HasValue) missing.Add("doanh nghiệp");
            if (facultyWeight.Value > 0 && !facultyScore.HasValue) missing.Add("giảng viên");
            if (missing.Count > 0)
            {
                status = "Chờ " + string.Join(" và ", missing);
            }
            else
            {
                finalScore = decimal.Round(
                    companyScore.GetValueOrDefault() * companyWeight.Value / 100m
                    + facultyScore.GetValueOrDefault() * facultyWeight.Value / 100m, 2);
            }
        }

        return new InternshipFinalGradeRow(
            placement.Id, semester.Id, semester.Name, semester.AcademicYear, courseClass?.Name ?? "—", courseClass?.Code ?? "—",
            placement.Student.StudentCode ?? "", placement.Student.FullName,
            placement.Company.Name, placement.Opportunity?.Title ?? (placement.IsSelfArranged ? placement.PositionTitle : "—"),
            placement.FacultyAdvisor?.FullName, companyScore, facultyScore, finalScore, status);
    }
}
