using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class GradeAppealsController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken ct)
    {
        ViewData["Title"] = "Phúc khảo"; ViewData["Section"] = "Phúc khảo"; ViewData["Nav"] = "appeals";
        var id = User.GetUserId();
        var semesters = await db.TeamMembers.AsNoTracking().Where(item => item.StudentId == id)
            .Select(item => item.SemesterId).Distinct().ToListAsync(ct);
        var selectedSemesterId = semesterId ?? semesters.Select(value => (Guid?)value).FirstOrDefault();
        ViewBag.Semesters = new SelectList(await db.Semesters.AsNoTracking().Where(item => semesters.Contains(item.Id))
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(ct), "Id", "Label", selectedSemesterId);
        var teamIds = await db.TeamMembers.Where(x => x.StudentId == id && (!selectedSemesterId.HasValue || x.SemesterId == selectedSemesterId))
            .Select(x => x.TeamId).ToListAsync(ct);
        ViewBag.Evaluations = await db.Evaluations.Include(x => x.Rubric)
            .Where(x => teamIds.Contains(x.TeamId) && x.IsPublished)
            .Select(x => new { x.Id, Label = x.Rubric.Name + " · " + x.TotalScore }).ToListAsync(ct);
        var appeals = await db.GradeAppeals.Where(x => x.StudentId == id && teamIds.Contains(x.TeamId))
            .Include(x => x.Evaluation).ThenInclude(x => x!.Rubric)
            .Include(x => x.AssignedTo)
            .Include(x => x.Events).ThenInclude(x => x.Actor)
            .OrderByDescending(x => x.SubmittedAt).ToListAsync(ct);
        ViewBag.CanSubmit = true;
        return View(appeals);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid evaluationId, string reason, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var evaluation = await db.Evaluations.FirstOrDefaultAsync(item => item.Id == evaluationId && item.IsPublished
            && db.TeamMembers.Any(member => member.TeamId == item.TeamId && member.StudentId == studentId), ct);
        if (evaluation is null) return NotFound();
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5 || reason.Trim().Length > 2000)
        { TempData["Error"] = "Lý do phúc khảo cần từ 5 đến 2.000 ký tự."; return RedirectToAction(nameof(Index)); }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await db.GradeAppeals.AnyAsync(item => item.StudentId == studentId && item.EvaluationId == evaluationId
            && item.Status == GradeAppealStatuses.Pending, ct))
        {
            TempData["Error"] = "Phiếu này đã có yêu cầu phúc khảo đang chờ xử lý.";
            return RedirectToAction(nameof(Index));
        }

        var now = DateTimeOffset.UtcNow;
        var appeal = new GradeAppeal
        {
            Id = Guid.NewGuid(), TeamId = evaluation.TeamId, StudentId = studentId,
            EvaluationId = evaluation.Id, Reason = reason.Trim(), SubmittedAt = now,
            Status = GradeAppealStatuses.Pending
        };
        appeal.Events.Add(NewEvent(appeal.Id, studentId, "Gửi yêu cầu phúc khảo", null,
            appeal.Status, appeal.Reason, now));
        db.GradeAppeals.Add(appeal);
        await NotifyManagersAsync(evaluation.TeamId, "Có yêu cầu phúc khảo mới",
            "Sinh viên gửi yêu cầu cần xem xét.", $"/Admin/GradeAppeals#{appeal.Id}", ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã gửi yêu cầu phúc khảo.";
        var semesterId = await db.Teams.Where(item => item.Id == evaluation.TeamId).Select(item => item.SemesterId).FirstAsync(ct);
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    private async Task NotifyManagersAsync(Guid teamId, string title, string body, string link, CancellationToken ct)
    {
        var semester = await db.Teams.Where(item => item.Id == teamId)
            .Select(item => new { item.SemesterId, item.Semester.Department }).FirstAsync(ct);
        var recipients = new Dictionary<Guid, AppUser>();
        foreach (var role in new[] { "Admin", "TrainingManager" })
            foreach (var user in await users.GetUsersInRoleAsync(role))
                if (user.IsActive) recipients[user.Id] = user;
        foreach (var user in await users.GetUsersInRoleAsync("DepartmentHead"))
            if (user.IsActive && !string.IsNullOrWhiteSpace(semester.Department)
                && user.Department == semester.Department) recipients[user.Id] = user;
        foreach (var user in recipients.Values)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = user.Id, SemesterId = semester.SemesterId,
                Title = title, Body = body, Link = link, CreatedAt = DateTimeOffset.UtcNow
            });
    }

    private static GradeAppealEvent NewEvent(Guid appealId, Guid actorId, string action,
        string? fromStatus, string toStatus, string note, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), GradeAppealId = appealId, ActorId = actorId,
        Action = action, FromStatus = fromStatus, ToStatus = toStatus, Note = note, CreatedAt = now
    };
}
