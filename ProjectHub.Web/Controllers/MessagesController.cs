using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class MessagesController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    private Guid UserId => User.GetUserId();
    private bool HasInstitutionWideAccess => User.IsInRole("Admin") || User.IsInRole("TrainingManager");

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Trao đổi";
        ViewData["Section"] = "Trao đổi";
        ViewData["Nav"] = "messages";
        var rows = await (await AccessibleAsync(ct)).Include(thread => thread.Messages)
            .OrderByDescending(thread => thread.CreatedAt).ToListAsync(ct);
        return View(rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string subject, Guid? teamId, Guid? placementId, string body, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(subject) || subject.Trim().Length > 220
            || string.IsNullOrWhiteSpace(body) || body.Trim().Length > 3000
            || (teamId is null) == (placementId is null))
        {
            TempData["Error"] = "Chọn đúng một nhóm hoặc nơi thực tập, nhập chủ đề và nội dung không quá 3.000 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        if (User.IsInRole("DepartmentHead"))
        {
            var user = await users.GetUserAsync(User);
            if (string.IsNullOrWhiteSpace(user?.Department)) return Forbid();
            var department = user.Department.Trim();
            var inDepartment = teamId is Guid team
                ? await db.Teams.AnyAsync(item => item.Id == team && item.Semester.Department == department, ct)
                : await db.InternshipPlacements.AnyAsync(item => item.Id == placementId && item.Semester.Department == department, ct);
            if (!inDepartment) return Forbid();
        }
        else if (!HasInstitutionWideAccess)
        {
            if (teamId is Guid team && !await CanAccessTeamAsync(team, ct)) return Forbid();
            if (placementId is Guid placement && !await db.InternshipPlacements.AnyAsync(item => item.Id == placement
                && (item.StudentId == UserId || item.FacultyAdvisorId == UserId || item.CompanyMentorId == UserId), ct)) return Forbid();
        }

        var now = DateTimeOffset.UtcNow;
        var thread = new MessageThread
        {
            Id = Guid.NewGuid(), TeamId = teamId, PlacementId = placementId,
            CreatedById = UserId, Subject = subject.Trim(), CreatedAt = now
        };
        thread.Messages.Add(new ThreadMessage
        {
            Id = Guid.NewGuid(), ThreadId = thread.Id, SenderId = UserId,
            Body = body.Trim(), SentAt = now
        });
        db.MessageThreads.Add(thread);
        await db.SaveChangesAsync(ct);
        await NotifyParticipantsAsync(thread.TeamId, thread.PlacementId, thread.Id, thread.Subject, UserId, ct);
        return RedirectToAction(nameof(Open), new { id = thread.Id });
    }

    public async Task<IActionResult> Open(Guid id, CancellationToken ct)
    {
        var thread = await (await AccessibleAsync(ct)).Include(item => item.Messages).ThenInclude(item => item.Sender)
            .FirstOrDefaultAsync(item => item.Id == id, ct);
        if (thread is null) return NotFound();
        ViewData["Title"] = thread.Subject;
        ViewData["Section"] = "Trao đổi";
        return View(thread);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(Guid id, string body, CancellationToken ct)
    {
        var thread = await (await AccessibleAsync(ct)).FirstOrDefaultAsync(item => item.Id == id, ct);
        if (thread is null) return NotFound();
        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > 3000)
        {
            TempData["Error"] = "Nội dung trao đổi cần từ 1 đến 3.000 ký tự.";
            return RedirectToAction(nameof(Open), new { id });
        }
        db.ThreadMessages.Add(new ThreadMessage
        {
            Id = Guid.NewGuid(), ThreadId = id, SenderId = UserId,
            Body = body.Trim(), SentAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await NotifyParticipantsAsync(thread.TeamId, thread.PlacementId, thread.Id, thread.Subject, UserId, ct);
        return RedirectToAction(nameof(Open), new { id });
    }

    private async Task<IQueryable<MessageThread>> AccessibleAsync(CancellationToken ct)
    {
        var query = db.MessageThreads.AsQueryable();
        if (HasInstitutionWideAccess) return query;

        if (User.IsInRole("DepartmentHead"))
        {
            var user = await users.GetUserAsync(User);
            var department = user?.Department.Trim();
            if (string.IsNullOrWhiteSpace(department)) return query.Where(_ => false);
            return query.Where(thread =>
                (thread.TeamId != null && db.Teams.Any(team => team.Id == thread.TeamId && team.Semester.Department == department))
                || (thread.PlacementId != null && db.InternshipPlacements.Any(placement => placement.Id == thread.PlacementId && placement.Semester.Department == department)));
        }

        return query.Where(thread => thread.CreatedById == UserId
            || (thread.TeamId != null && db.TeamMembers.Any(member => member.TeamId == thread.TeamId && member.StudentId == UserId))
            || (thread.TeamId != null && db.Teams.Any(team => team.Id == thread.TeamId && team.Topic != null && team.Topic.LecturerId == UserId))
            || (thread.TeamId != null && db.ReviewerAssignments.Any(assignment => assignment.TeamId == thread.TeamId && assignment.ReviewerId == UserId))
            || (thread.TeamId != null && db.DefenseCommitteeMembers.Any(assignment => assignment.DefenseSession.TeamId == thread.TeamId && assignment.LecturerId == UserId))
            || (thread.PlacementId != null && db.InternshipPlacements.Any(placement => placement.Id == thread.PlacementId
                && (placement.StudentId == UserId || placement.FacultyAdvisorId == UserId || placement.CompanyMentorId == UserId))));
    }

    private async Task<bool> CanAccessTeamAsync(Guid teamId, CancellationToken ct) =>
        await db.TeamMembers.AnyAsync(item => item.TeamId == teamId && item.StudentId == UserId, ct)
        || await db.Teams.AnyAsync(item => item.Id == teamId && item.Topic != null && item.Topic.LecturerId == UserId, ct)
        || await db.ReviewerAssignments.AnyAsync(item => item.TeamId == teamId && item.ReviewerId == UserId, ct)
        || await db.DefenseCommitteeMembers.AnyAsync(item => item.DefenseSession.TeamId == teamId && item.LecturerId == UserId, ct);

    private async Task NotifyParticipantsAsync(Guid? teamId, Guid? placementId, Guid threadId, string subject, Guid senderId, CancellationToken ct)
    {
        var recipients = new HashSet<Guid>();
        if (teamId is Guid team)
        {
            recipients.UnionWith(await db.TeamMembers.Where(item => item.TeamId == team).Select(item => item.StudentId).ToListAsync(ct));
            var advisor = await db.Teams.Where(item => item.Id == team && item.Topic != null)
                .Select(item => (Guid?)item.Topic!.LecturerId).FirstOrDefaultAsync(ct);
            if (advisor.HasValue) recipients.Add(advisor.Value);
            var reviewer = await db.ReviewerAssignments.Where(item => item.TeamId == team)
                .Select(item => (Guid?)item.ReviewerId).FirstOrDefaultAsync(ct);
            if (reviewer.HasValue) recipients.Add(reviewer.Value);
            recipients.UnionWith(await db.DefenseCommitteeMembers.Where(item => item.DefenseSession.TeamId == team)
                .Select(item => item.LecturerId).ToListAsync(ct));
        }
        if (placementId is Guid placement)
        {
            var people = await db.InternshipPlacements.Where(item => item.Id == placement)
                .Select(item => new { item.StudentId, item.FacultyAdvisorId, item.CompanyMentorId }).FirstOrDefaultAsync(ct);
            if (people is not null)
            {
                recipients.Add(people.StudentId);
                if (people.FacultyAdvisorId.HasValue) recipients.Add(people.FacultyAdvisorId.Value);
                if (people.CompanyMentorId.HasValue) recipients.Add(people.CompanyMentorId.Value);
            }
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var recipient in recipients.Where(item => item != senderId))
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = recipient, Title = "Tin nhắn mới", Body = subject,
                Link = $"/Messages/Open/{threadId}", CreatedAt = now
            });
        await db.SaveChangesAsync(ct);
    }
}
