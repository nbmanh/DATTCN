using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class InternshipEvaluationService(AppDbContext db)
{
    public async Task<(bool Success, string Message)> SaveAsync(Guid placementId, Guid evaluatorId, InternshipEvaluatorKind kind,
        Guid rubricId, IReadOnlyCollection<InternshipEvaluationCriterionInput> scores, string comments, bool? employmentOffer, CancellationToken ct)
    {
        var purpose = kind switch
        {
            InternshipEvaluatorKind.CompanyMentor => RubricPurpose.InternshipCompany,
            InternshipEvaluatorKind.FacultyAdvisor => RubricPurpose.InternshipFaculty,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var rubric = await db.Rubrics.Include(x => x.Criteria).FirstOrDefaultAsync(x => x.Id == rubricId && x.Purpose == purpose && x.IsPublished, ct);
        if (rubric is null || rubric.Criteria.Count == 0 || rubric.Criteria.Sum(x => x.WeightPercentage) != 100m)
            return (false, "Chưa có phiếu đánh giá hợp lệ được công bố cho vai trò này.");

        var criteria = rubric.Criteria.ToDictionary(x => x.Id);
        if (scores.Count != criteria.Count || scores.Select(x => x.CriterionId).Distinct().Count() != criteria.Count
            || !scores.Select(x => x.CriterionId).ToHashSet().SetEquals(criteria.Keys))
            return (false, "Các tiêu chí gửi lên không khớp phiếu đánh giá. Hãy tải lại trang.");
        foreach (var line in scores)
            if (line.Score < 0 || line.Score > criteria[line.CriterionId].MaxScore)
                return (false, $"Điểm tiêu chí ‘{criteria[line.CriterionId].Name}’ phải từ 0 đến {criteria[line.CriterionId].MaxScore}.");

        var evaluation = await db.InternshipEvaluations.Include(x => x.Grades)
            .FirstOrDefaultAsync(x => x.PlacementId == placementId && x.EvaluatorId == evaluatorId && x.Kind == kind, ct);
        if (evaluation is null)
        {
            evaluation = new InternshipEvaluation { Id = Guid.NewGuid(), PlacementId = placementId, EvaluatorId = evaluatorId, Kind = kind };
            db.InternshipEvaluations.Add(evaluation);
        }
        db.InternshipEvaluationGrades.RemoveRange(evaluation.Grades);
        var lines = scores.ToDictionary(x => x.CriterionId);
        evaluation.RubricId = rubric.Id;
        evaluation.RubricVersion = rubric.Version;
        evaluation.Score = decimal.Round(rubric.Criteria.Sum(criterion =>
            lines[criterion.Id].Score / criterion.MaxScore * 10m * criterion.WeightPercentage / 100m), 2);
        evaluation.Comments = comments.Trim();
        evaluation.EmploymentOffer = employmentOffer;
        evaluation.IsPublished = false;
        evaluation.EvaluatedAt = DateTimeOffset.UtcNow;
        evaluation.Grades = rubric.Criteria.Select(criterion => new InternshipEvaluationGrade
        {
            Id = Guid.NewGuid(), CriterionId = criterion.Id, Score = lines[criterion.Id].Score,
            Comment = lines[criterion.Id].Comment.Trim()
        }).ToList();
        await db.SaveChangesAsync(ct);
        return (true, $"Đã lưu phiếu đánh giá theo rubric phiên bản {rubric.Version}.");
    }
}
