using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class CalendarController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Lịch chung";
        ViewData["Section"] = "Lịch chung";
        ViewData["Nav"] = "calendar";
        var userId = User.GetUserId();
        var semesterIds = await GetAccessibleSemesterIdsAsync(userId, ct);
        var teamIds = await GetAccessibleTeamIdsAsync(userId, semesterIds, ct);
        var canManageAll = User.IsInRole("Admin") || User.IsInRole("TrainingManager");
        var canCreate = canManageAll || User.IsInRole("DepartmentHead") || User.IsInRole("Lecturer");
        ViewBag.CanCreate = canCreate;
        ViewBag.CanCreateGlobal = canManageAll;
        var windowStart = DateTimeOffset.UtcNow.AddDays(-30);
        var windowEnd = DateTimeOffset.UtcNow.AddMonths(12);
        var semesters = await db.Semesters.AsNoTracking().Where(item => semesterIds.Contains(item.Id)
                && item.IsActive && !item.IsArchived)
            .OrderByDescending(item => item.IsActive).ThenByDescending(item => item.AcademicYear)
            .Select(item => new { item.Id, Label = item.CohortName + " · " + item.CourseName + " · " + item.Name })
            .ToListAsync(ct);
        ViewBag.Semesters = new SelectList(semesters, "Id", "Label");

        var events = new List<CalendarEventListItem>();
        var directEvents = await db.CalendarEvents.AsNoTracking()
            .Where(item => item.SemesterId == null || semesterIds.Contains(item.SemesterId.Value))
            .Where(item => item.TeamId == null || teamIds.Contains(item.TeamId.Value))
            .Where(item => item.StartsAt < windowEnd && item.EndsAt >= windowStart)
            .OrderBy(item => item.StartsAt).Take(500).ToListAsync(ct);
        events.AddRange(directEvents.Select(item => new CalendarEventListItem(
            item.Title, item.Location, item.Description, item.StartsAt, item.EndsAt, "Sự kiện")));

        var milestones = await db.Milestones.AsNoTracking()
            .Where(item => semesterIds.Contains(item.SemesterId)
                && item.DueAt >= windowStart && item.DueAt <= windowEnd)
            .OrderBy(item => item.DueAt).Take(500).ToListAsync(ct);
        events.AddRange(milestones.Select(item => new CalendarEventListItem(
            "Hạn nộp · " + item.Title, "", item.Description,
            item.DueAt, item.DueAt.AddMinutes(30), "Mốc đồ án")));

        var meetings = await db.GuidanceMeetings.AsNoTracking()
            .Where(item => teamIds.Contains(item.TeamId)
                && item.Status != GuidanceMeetingStatus.Declined && item.Status != GuidanceMeetingStatus.Cancelled
                && item.StartsAt < windowEnd && item.EndsAt >= windowStart)
            .Include(item => item.Team).ThenInclude(team => team.Topic)
            .OrderBy(item => item.StartsAt).Take(500).ToListAsync(ct);
        events.AddRange(meetings.Select(item => new CalendarEventListItem(
            $"Hướng dẫn · {item.Team.Topic?.Title ?? item.Team.Name}", item.Location,
            $"{MeetingStatus(item.Status)} · {item.Agenda}", item.StartsAt, item.EndsAt, "Lịch hướng dẫn")));

        var defenses = await (from session in db.DefenseSessions.AsNoTracking()
                              join team in db.Teams.AsNoTracking() on session.TeamId equals team.Id
                              join topic in db.Topics.AsNoTracking() on team.TopicId equals topic.Id
                              where semesterIds.Contains(session.SemesterId) && teamIds.Contains(team.Id)
                                  && session.StartsAt < windowEnd && session.EndsAt >= windowStart
                              orderby session.StartsAt
                              select new CalendarEventListItem(
                                  "Bảo vệ · " + topic.Title + " · " + team.Name, session.Room,
                                  "Lịch bảo vệ đồ án", session.StartsAt, session.EndsAt, "Bảo vệ"))
            .Take(500).ToListAsync(ct);
        events.AddRange(defenses);

        var internshipDeadlines = await db.Semesters.AsNoTracking()
            .Where(item => semesterIds.Contains(item.Id) && item.Kind == SemesterKind.Internship)
            .Select(item => new { item.Name, item.InternshipProgressReportDueAt, item.InternshipFinalReportDueAt })
            .ToListAsync(ct);
        foreach (var semester in internshipDeadlines)
        {
            if (semester.InternshipProgressReportDueAt is DateTimeOffset progressDue && progressDue >= windowStart && progressDue <= windowEnd)
                events.Add(new CalendarEventListItem("Hạn nộp báo cáo tiến độ thực tập", "", semester.Name,
                    progressDue, progressDue.AddMinutes(30), "Mốc thực tập"));
            if (semester.InternshipFinalReportDueAt is DateTimeOffset finalDue && finalDue >= windowStart && finalDue <= windowEnd)
                events.Add(new CalendarEventListItem("Hạn nộp báo cáo cuối kỳ thực tập", "", semester.Name,
                    finalDue, finalDue.AddMinutes(30), "Mốc thực tập"));
        }

        return View(events.OrderBy(item => item.StartsAt).Take(1000).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? title, string? location, string? description,
        DateTimeOffset startsAt, DateTimeOffset endsAt, Guid? semesterId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var canManageAll = User.IsInRole("Admin") || User.IsInRole("TrainingManager");
        if (!(canManageAll || User.IsInRole("DepartmentHead") || User.IsInRole("Lecturer"))) return Forbid();
        var semesterIds = await GetAccessibleSemesterIdsAsync(userId, ct);
        var trimmedTitle = (title ?? string.Empty).Trim();
        var trimmedLocation = (location ?? string.Empty).Trim();
        var trimmedDescription = (description ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedTitle) || trimmedTitle.Length > 200 || trimmedLocation.Length > 300
            || trimmedDescription.Length > 3000 || endsAt <= startsAt || endsAt - startsAt > TimeSpan.FromDays(31))
        {
            TempData["Error"] = "Kiểm tra tiêu đề, nội dung và thời gian sự kiện (tối đa 31 ngày).";
            return RedirectToAction(nameof(Index));
        }
        if (semesterId is null && !canManageAll)
        {
            TempData["Error"] = "Chọn đợt mà bạn được phân công để đăng sự kiện.";
            return RedirectToAction(nameof(Index));
        }
        if (semesterId is Guid selectedSemesterId && (!semesterIds.Contains(selectedSemesterId)
            || !await db.Semesters.AnyAsync(item => item.Id == selectedSemesterId && item.IsActive && !item.IsArchived, ct)))
            return NotFound();

        var item = new CalendarEvent
        {
            Id = Guid.NewGuid(), CreatedById = userId, SemesterId = semesterId,
            Title = trimmedTitle, Location = trimmedLocation, Description = trimmedDescription,
            StartsAt = startsAt, EndsAt = endsAt
        };
        db.CalendarEvents.Add(item);
        if (semesterId is Guid notifySemesterId)
        {
            var recipients = await GetSemesterParticipantsAsync(notifySemesterId, userId, ct);
            var now = DateTimeOffset.UtcNow;
            foreach (var recipientId in recipients)
                db.AppNotifications.Add(new AppNotification
                {
                    Id = Guid.NewGuid(), UserId = recipientId, SemesterId = notifySemesterId,
                    Title = "Có sự kiện mới trong lịch", Body = $"{item.Title} · {startsAt.ToLocalTime():dd/MM/yyyy HH:mm}",
                    Link = "/Calendar", CreatedAt = now
                });
        }
        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã đăng sự kiện lên lịch.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<HashSet<Guid>> GetAccessibleSemesterIdsAsync(Guid userId, CancellationToken ct)
    {
        var ids = new HashSet<Guid>();
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager"))
            return (await db.Semesters.AsNoTracking().Select(item => item.Id).ToListAsync(ct)).ToHashSet();

        if (User.IsInRole("DepartmentHead"))
        {
            var user = await users.FindByIdAsync(userId.ToString());
            if (!string.IsNullOrWhiteSpace(user?.Department))
                ids.UnionWith(await db.Semesters.AsNoTracking().Where(item => item.Department == user.Department)
                    .Select(item => item.Id).ToListAsync(ct));
        }
        if (User.IsInRole("Lecturer"))
        {
            ids.UnionWith(await db.Semesters.AsNoTracking().Where(item => item.LecturerId == userId
                    || item.Topics.Any(topic => topic.LecturerId == userId))
                .Select(item => item.Id).ToListAsync(ct));
            ids.UnionWith(await db.Teams.AsNoTracking().Where(item => item.Topic!.LecturerId == userId
                    || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == userId)
                    || db.DefenseCommitteeMembers.Any(member => member.DefenseSession.TeamId == item.Id && member.LecturerId == userId))
                .Select(item => item.SemesterId).ToListAsync(ct));
            ids.UnionWith(await db.InternshipPlacements.AsNoTracking().Where(item => item.FacultyAdvisorId == userId)
                .Select(item => item.SemesterId).ToListAsync(ct));
        }
        if (User.IsInRole("Student"))
        {
            ids.UnionWith(await db.SemesterStudentRecords.AsNoTracking().Where(item => item.StudentId == userId)
                .Select(item => item.SemesterId).ToListAsync(ct));
            ids.UnionWith(await db.TeamMembers.AsNoTracking().Where(item => item.StudentId == userId)
                .Select(item => item.SemesterId).ToListAsync(ct));
            ids.UnionWith(await db.InternshipPlacements.AsNoTracking().Where(item => item.StudentId == userId)
                .Select(item => item.SemesterId).ToListAsync(ct));
            ids.UnionWith(await db.InternshipApplications.AsNoTracking().Where(item => item.StudentId == userId)
                .Select(item => item.Opportunity.SemesterId).ToListAsync(ct));
        }
        if (User.IsInRole("EnterpriseMentor"))
        {
            var companyIds = await db.Companies.AsNoTracking().Where(item => item.AccountUserId == userId)
                .Select(item => item.Id).ToListAsync(ct);
            ids.UnionWith(await db.InternshipOpportunities.AsNoTracking().Where(item => companyIds.Contains(item.CompanyId))
                .Select(item => item.SemesterId).ToListAsync(ct));
            ids.UnionWith(await db.InternshipPlacements.AsNoTracking().Where(item => companyIds.Contains(item.CompanyId)
                    && item.CompanyMentorId == userId)
                .Select(item => item.SemesterId).ToListAsync(ct));
        }
        return ids;
    }

    private async Task<HashSet<Guid>> GetAccessibleTeamIdsAsync(Guid userId, HashSet<Guid> semesterIds, CancellationToken ct)
    {
        if (semesterIds.Count == 0) return [];
        if (User.IsInRole("Admin") || User.IsInRole("TrainingManager") || User.IsInRole("DepartmentHead"))
        {
            var includeStudentTeams = User.IsInRole("Student");
            return (await db.Teams.AsNoTracking().Where(item => semesterIds.Contains(item.SemesterId)
                && (item.TopicId != null || includeStudentTeams && item.Members.Any(member => member.StudentId == userId)))
                .Select(item => item.Id).ToListAsync(ct)).ToHashSet();
        }

        var ids = new HashSet<Guid>();
        if (User.IsInRole("Student"))
            ids.UnionWith(await db.TeamMembers.AsNoTracking().Where(item => item.StudentId == userId)
                .Select(item => item.TeamId).ToListAsync(ct));
        if (User.IsInRole("Lecturer"))
            ids.UnionWith(await db.Teams.AsNoTracking().Where(item => semesterIds.Contains(item.SemesterId)
                    && ((item.Topic != null && item.Topic.LecturerId == userId) || item.Semester.LecturerId == userId
                        || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == userId)
                        || db.DefenseCommitteeMembers.Any(member => member.DefenseSession.TeamId == item.Id && member.LecturerId == userId)))
                .Select(item => item.Id).ToListAsync(ct));
        return ids;
    }

    private async Task<HashSet<Guid>> GetSemesterParticipantsAsync(Guid semesterId, Guid excludedUserId, CancellationToken ct)
    {
        var ids = new HashSet<Guid>();
        ids.UnionWith(await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Select(item => item.StudentId).ToListAsync(ct));
        ids.UnionWith(await db.TeamMembers.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Select(item => item.StudentId).ToListAsync(ct));
        var placements = db.InternshipPlacements.AsNoTracking().Where(item => item.SemesterId == semesterId);
        ids.UnionWith(await placements.Select(item => item.StudentId).ToListAsync(ct));
        ids.UnionWith(await db.InternshipApplications.AsNoTracking().Where(item => item.Opportunity.SemesterId == semesterId)
            .Select(item => item.StudentId).ToListAsync(ct));
        ids.UnionWith(await placements.Where(item => item.FacultyAdvisorId.HasValue)
            .Select(item => item.FacultyAdvisorId!.Value).ToListAsync(ct));
        ids.UnionWith(await placements.Where(item => item.CompanyMentorId.HasValue)
            .Select(item => item.CompanyMentorId!.Value).ToListAsync(ct));
        ids.UnionWith(await db.Semesters.AsNoTracking().Where(item => item.Id == semesterId && item.LecturerId.HasValue)
            .Select(item => item.LecturerId!.Value).ToListAsync(ct));
        ids.UnionWith(await db.Teams.AsNoTracking().Where(item => item.SemesterId == semesterId && item.TopicId != null)
            .Select(item => item.Topic!.LecturerId).ToListAsync(ct));
        ids.UnionWith(await db.ReviewerAssignments.AsNoTracking().Where(item => item.Team.SemesterId == semesterId)
            .Select(item => item.ReviewerId).ToListAsync(ct));
        ids.UnionWith(await db.DefenseCommitteeMembers.AsNoTracking().Where(item => item.DefenseSession.SemesterId == semesterId)
            .Select(item => item.LecturerId).ToListAsync(ct));
        var companyIds = await db.InternshipPlacements.AsNoTracking().Where(item => item.SemesterId == semesterId)
            .Select(item => item.CompanyId).Distinct().ToListAsync(ct);
        companyIds.AddRange(await db.InternshipOpportunities.AsNoTracking()
            .Where(item => item.SemesterId == semesterId).Select(item => item.CompanyId).ToListAsync(ct));
        ids.UnionWith(await db.Companies.AsNoTracking().Where(item => companyIds.Contains(item.Id) && item.AccountUserId.HasValue)
            .Select(item => item.AccountUserId!.Value).ToListAsync(ct));
        ids.Remove(excludedUserId);
        return ids;
    }

    private static string MeetingStatus(GuidanceMeetingStatus status) => status switch
    {
        GuidanceMeetingStatus.Proposed => "Chờ giảng viên xác nhận",
        GuidanceMeetingStatus.Confirmed => "Đã xác nhận",
        GuidanceMeetingStatus.NeedsReschedule => "Cần chọn lại thời gian",
        GuidanceMeetingStatus.LogSubmitted => "Chờ xác nhận nhật ký",
        GuidanceMeetingStatus.Completed => "Đã hoàn tất",
        _ => "Đã kết thúc"
    };
}
