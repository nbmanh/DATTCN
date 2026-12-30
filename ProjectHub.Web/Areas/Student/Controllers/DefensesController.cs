using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class DefensesController(AppDbContext db) : Controller
{
    public sealed record StudentDefenseItem(
        Guid TeamId,
        string TeamName,
        string TopicTitle,
        string CourseName,
        string PeriodName,
        string CouncilCode,
        string Room,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        string ChairName,
        string SecretaryName,
        List<string> MemberNames,
        bool IsUpcoming
    );

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Nav"] = "defenses";
        ViewData["Title"] = "Lịch bảo vệ";
        ViewData["Section"] = "Lịch bảo vệ";

        var studentId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;

        var teams = await db.Teams.AsNoTracking()
            .Include(t => t.Semester)
            .Include(t => t.Topic)
            .Include(t => t.DefenseSession).ThenInclude(s => s!.Committee).ThenInclude(cm => cm.Lecturer)
            .Where(t => t.DefenseSession != null
                && !string.IsNullOrWhiteSpace(t.DefenseSession.Room)
                && t.Members.Any(m => m.StudentId == studentId))
            .OrderBy(t => t.DefenseSession!.StartsAt)
            .ToListAsync(ct);

        var items = teams.Select(t =>
        {
            var ds = t.DefenseSession!;
            var chair = ds.Committee.FirstOrDefault(c => c.Role == CommitteeRole.Chair)?.Lecturer?.FullName ?? "Chưa phân công";
            var secretary = ds.Committee.FirstOrDefault(c => c.Role == CommitteeRole.Secretary)?.Lecturer?.FullName ?? "Chưa phân công";
            var members = ds.Committee.Where(c => c.Role == CommitteeRole.Member)
                .Select(c => c.Lecturer?.FullName ?? "Ủy viên")
                .ToList();

            return new StudentDefenseItem(
                t.Id,
                t.Name,
                t.Topic?.Title ?? "Chưa đăng ký đề tài",
                t.Semester.CourseName,
                $"{t.Semester.AcademicYear} · {t.Semester.Name}",
                string.IsNullOrWhiteSpace(ds.CouncilCode) ? "Hội đồng bảo vệ" : ds.CouncilCode,
                ds.Room,
                ds.StartsAt,
                ds.EndsAt,
                chair,
                secretary,
                members,
                ds.EndsAt >= now
            );
        }).ToList();

        return View(items);
    }
}
