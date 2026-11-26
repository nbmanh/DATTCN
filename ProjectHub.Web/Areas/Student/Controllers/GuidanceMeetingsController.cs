using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class GuidanceMeetingsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, int page = 1, CancellationToken cancellationToken = default)
    {
        SetPage("Lịch hướng dẫn");
        var studentId = User.GetUserId();
        var semesterIds = await db.Teams.AsNoTracking()
            .Where(item => item.Members.Any(member => member.StudentId == studentId))
            .Select(item => item.SemesterId).Distinct().ToListAsync(cancellationToken);
        Guid? selectedSemesterId = semesterId.HasValue && semesterIds.Contains(semesterId.Value)
            ? semesterId : semesterIds.Count > 0 ? semesterIds[0] : null;
        var semesterOptions = await db.Semesters.AsNoTracking().Where(item => semesterIds.Contains(item.Id))
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(cancellationToken);
        ViewBag.Semesters = semesterOptions.Select(item => new SelectListItem(item.Label, item.Id.ToString(), item.Id == selectedSemesterId)).ToList();
        const int pageSize = 10;
        var meetingsQuery = db.GuidanceMeetings.AsNoTracking()
            .Where(item => item.Team.Members.Any(member => member.StudentId == studentId)
                && selectedSemesterId != null && item.Team.SemesterId == selectedSemesterId)
            .Include(item => item.Team).ThenInclude(item => item.Topic).ThenInclude(item => item!.Lecturer)
            .Include(item => item.Team).ThenInclude(item => item.Semester).ThenInclude(item => item.Lecturer)
            .Include(item => item.Team).ThenInclude(item => item.Members).ThenInclude(item => item.Student)
            .Include(item => item.RequestedBy)
            .Include(item => item.ReviewedBy)
            .Include(item => item.Events).ThenInclude(item => item.Actor)
            .OrderBy(item => item.Status == GuidanceMeetingStatus.Proposed ? 0
                : item.Status == GuidanceMeetingStatus.NeedsReschedule ? 1
                : item.Status == GuidanceMeetingStatus.LogSubmitted ? 2
                : item.Status == GuidanceMeetingStatus.Confirmed ? 3 : 4)
            .ThenByDescending(item => item.StartsAt);
        var meetingCount = await meetingsQuery.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)Math.Ceiling(meetingCount / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        ViewBag.Page = page;
        ViewBag.PageCount = pageCount;
        var meetings = await meetingsQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        ViewBag.SemesterId = selectedSemesterId;
        ViewBag.CanCreate = selectedSemesterId != null && await db.Teams.AnyAsync(item => item.SemesterId == selectedSemesterId
            && item.Semester.IsActive && !item.Semester.IsArchived
            && item.Topic != null && item.Members.Any(member => member.StudentId == studentId), cancellationToken);
        return View(meetings.Select(ToListItem).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        SetPage("Đặt lịch hướng dẫn");
        var model = new GuidanceMeetingFormViewModel { StartsAt = DateTimeOffset.Now.AddDays(1).Date.AddHours(9), EndsAt = DateTimeOffset.Now.AddDays(1).Date.AddHours(10) };
        await PopulateTeamsAsync(model, User.GetUserId(), cancellationToken);
        if (model.Teams.Count == 0)
        {
            TempData["Error"] = "Bạn chưa có nhóm đồ án đang hoạt động được phân công giảng viên hướng dẫn.";
            return RedirectToAction(nameof(Index));
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(GuidanceMeetingFormViewModel model, CancellationToken cancellationToken)
    {
        SetPage("Đặt lịch hướng dẫn");
        var studentId = User.GetUserId();
        var team = await db.Teams.Include(item => item.Topic).Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == model.TeamId && item.Semester.IsActive && !item.Semester.IsArchived
                && item.Topic != null && item.Members.Any(member => member.StudentId == studentId), cancellationToken);
        if (team is null)
            ModelState.AddModelError(nameof(model.TeamId), "Chọn nhóm đồ án đang hoạt động của bạn.");
        ValidateTime(ModelState, model.StartsAt, model.EndsAt, nameof(model.StartsAt));

        if (!ModelState.IsValid || team is null)
        {
            await PopulateTeamsAsync(model, studentId, cancellationToken);
            return View(model);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await HasOpenMeetingAsync(team.Id, null, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            ModelState.AddModelError(string.Empty, "Nhóm đang có một lịch hẹn chưa hoàn tất.");
            await PopulateTeamsAsync(model, studentId, cancellationToken);
            return View(model);
        }

        var now = DateTimeOffset.UtcNow;
        var meeting = new GuidanceMeeting
        {
            Id = Guid.NewGuid(), TeamId = team.Id, RequestedById = studentId,
            StartsAt = model.StartsAt, EndsAt = model.EndsAt,
            Location = model.Location.Trim(), Agenda = model.Agenda.Trim(), CreatedAt = now,
            Status = GuidanceMeetingStatus.Proposed
        };
        meeting.Events.Add(NewEvent(meeting.Id, studentId, "Đề nghị lịch hướng dẫn", null, meeting.Status, meeting.Agenda, now));
        db.GuidanceMeetings.Add(meeting);
        await NotifyLecturerAsync(team, "Có lịch hướng dẫn cần xác nhận", $"{team.Name} · {model.StartsAt.ToLocalTime():dd/MM/yyyy HH:mm}", $"/Lecturer/GuidanceMeetings#{meeting.Id}");
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            ModelState.AddModelError(string.Empty, "Nhóm đã có lịch hẹn chưa hoàn tất. Hãy tải lại danh sách.");
            await PopulateTeamsAsync(model, studentId, cancellationToken);
            return View(model);
        }
        TempData["Status"] = "Đã gửi lịch hẹn cho giảng viên hướng dẫn.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitLog(Guid id, GuidanceMeetingLogViewModel model, CancellationToken cancellationToken)
    {
        var studentId = User.GetUserId();
        var meeting = await db.GuidanceMeetings.Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Team).ThenInclude(item => item.Semester)
            .Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id && item.Team.Members.Any(member => member.StudentId == studentId), cancellationToken);
        if (meeting is null) return NotFound();
        if (!meeting.Team.Semester.IsActive || meeting.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; lịch hướng dẫn chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (meeting.Status != GuidanceMeetingStatus.Confirmed || meeting.EndsAt > DateTimeOffset.UtcNow || model.Id != id || !ModelState.IsValid)
        {
            TempData["Error"] = "Chỉ gửi nhật ký cho buổi đã diễn ra và được xác nhận lịch.";
            return RedirectToAction(nameof(Index));
        }

        var previous = meeting.Status;
        var now = DateTimeOffset.UtcNow;
        meeting.MeetingNotes = model.MeetingNotes.Trim();
        meeting.NextSteps = model.NextSteps.Trim();
        meeting.Status = GuidanceMeetingStatus.LogSubmitted;
        meeting.Events.Add(NewEvent(meeting.Id, studentId, "Gửi nhật ký buổi hướng dẫn", previous, meeting.Status, meeting.MeetingNotes, now));
        await NotifyLecturerAsync(meeting.Team, "Nhật ký hướng dẫn cần xác nhận", meeting.Team.Name, $"/Lecturer/GuidanceMeetings#{meeting.Id}");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Buổi hướng dẫn vừa được cập nhật. Hãy tải lại trang.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã gửi nhật ký cho giảng viên xác nhận.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(Guid id, RescheduleGuidanceMeetingViewModel model, CancellationToken cancellationToken)
    {
        var studentId = User.GetUserId();
        var meeting = await db.GuidanceMeetings.Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Team).ThenInclude(item => item.Semester)
            .Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id && item.Team.Members.Any(member => member.StudentId == studentId), cancellationToken);
        if (meeting is null) return NotFound();
        if (!meeting.Team.Semester.IsActive || meeting.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; lịch hướng dẫn chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        ValidateTime(ModelState, model.StartsAt, model.EndsAt, nameof(model.StartsAt));
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Lịch mới phải bắt đầu sau 10 phút và kết thúc trong tối đa 4 giờ.";
            return RedirectToAction(nameof(Index));
        }
        if (meeting.Status is not (GuidanceMeetingStatus.NeedsReschedule or GuidanceMeetingStatus.Confirmed)
            || (meeting.Status == GuidanceMeetingStatus.Confirmed && meeting.StartsAt <= DateTimeOffset.UtcNow)
            )
        {
            TempData["Error"] = "Lịch này không thể đổi vào lúc này.";
            return RedirectToAction(nameof(Index));
        }
        if (await HasOpenMeetingAsync(meeting.TeamId, meeting.Id, cancellationToken))
        {
            TempData["Error"] = "Nhóm đang có một lịch hẹn khác chưa hoàn tất.";
            return RedirectToAction(nameof(Index));
        }

        var previous = meeting.Status;
        var now = DateTimeOffset.UtcNow;
        meeting.StartsAt = model.StartsAt;
        meeting.EndsAt = model.EndsAt;
        meeting.Location = model.Location.Trim();
        meeting.Status = GuidanceMeetingStatus.Proposed;
        meeting.ReviewNote = "";
        meeting.Events.Add(NewEvent(meeting.Id, studentId, "Đề nghị đổi lịch", previous, meeting.Status, "Sinh viên đề nghị khung giờ mới.", now));
        await NotifyLecturerAsync(meeting.Team, "Lịch hướng dẫn đã được đề xuất lại", $"{meeting.Team.Name} · {model.StartsAt.ToLocalTime():dd/MM/yyyy HH:mm}", $"/Lecturer/GuidanceMeetings#{meeting.Id}");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Buổi hướng dẫn vừa được cập nhật. Hãy tải lại trang.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã gửi thời gian mới cho giảng viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var studentId = User.GetUserId();
        var meeting = await db.GuidanceMeetings.Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Team).ThenInclude(item => item.Semester)
            .Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id && item.Team.Members.Any(member => member.StudentId == studentId), cancellationToken);
        if (meeting is null) return NotFound();
        if (!meeting.Team.Semester.IsActive || meeting.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; lịch hướng dẫn chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (meeting.Status is not (GuidanceMeetingStatus.Proposed or GuidanceMeetingStatus.Confirmed or GuidanceMeetingStatus.NeedsReschedule)
            || (meeting.Status == GuidanceMeetingStatus.Confirmed && meeting.StartsAt <= DateTimeOffset.UtcNow))
        {
            TempData["Error"] = "Buổi hướng dẫn này không thể hủy.";
            return RedirectToAction(nameof(Index));
        }

        var previous = meeting.Status;
        var now = DateTimeOffset.UtcNow;
        meeting.Status = GuidanceMeetingStatus.Cancelled;
        meeting.Events.Add(NewEvent(meeting.Id, studentId, "Hủy lịch hẹn", previous, meeting.Status, "Sinh viên đã hủy lịch.", now));
        await NotifyLecturerAsync(meeting.Team, "Lịch hướng dẫn đã bị hủy", meeting.Team.Name, $"/Lecturer/GuidanceMeetings#{meeting.Id}");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Buổi hướng dẫn vừa được cập nhật. Hãy tải lại trang.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã hủy lịch hẹn.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateTeamsAsync(GuidanceMeetingFormViewModel model, Guid studentId, CancellationToken cancellationToken)
    {
        var teams = await db.Teams.AsNoTracking()
            .Where(item => item.Semester.IsActive && !item.Semester.IsArchived && item.Topic != null
                && item.Members.Any(member => member.StudentId == studentId))
            .OrderBy(item => item.Semester.Name).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.Name + " · " + item.Topic!.Title + " · " + item.Semester.Name })
            .ToListAsync(cancellationToken);
        model.Teams = teams.Select(item => new SelectListItem(item.Label, item.Id.ToString(), item.Id == model.TeamId)).ToList();
    }

    private Task<bool> HasOpenMeetingAsync(Guid teamId, Guid? exceptId, CancellationToken cancellationToken) =>
        db.GuidanceMeetings.AnyAsync(item => item.TeamId == teamId && item.Id != exceptId
            && (item.Status == GuidanceMeetingStatus.Proposed || item.Status == GuidanceMeetingStatus.Confirmed
                || item.Status == GuidanceMeetingStatus.NeedsReschedule || item.Status == GuidanceMeetingStatus.LogSubmitted), cancellationToken);

    private Task NotifyLecturerAsync(Team team, string title, string body, string link)
    {
        var lecturerId = team.Topic?.LecturerId ?? team.Semester.LecturerId;
        if (lecturerId is null) return Task.CompletedTask;
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = lecturerId.Value, SemesterId = team.SemesterId,
            Title = title, Body = body, Link = link, CreatedAt = DateTimeOffset.UtcNow
        });
        return Task.CompletedTask;
    }

    private static void ValidateTime(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelState,
        DateTimeOffset startsAt, DateTimeOffset endsAt, string field)
    {
        if (startsAt <= DateTimeOffset.Now.AddMinutes(10))
            modelState.AddModelError(field, "Lịch hẹn cần bắt đầu sau ít nhất 10 phút.");
        if (endsAt <= startsAt || endsAt - startsAt > TimeSpan.FromHours(4))
            modelState.AddModelError(field, "Thời lượng buổi hẹn phải từ 1 phút đến 4 giờ.");
    }

    private static GuidanceMeetingEvent NewEvent(Guid meetingId, Guid actorId, string action,
        GuidanceMeetingStatus? from, GuidanceMeetingStatus to, string note, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), GuidanceMeetingId = meetingId, ActorId = actorId,
        Action = action, FromStatus = from, ToStatus = to, Note = note, CreatedAt = now
    };

    private static GuidanceMeetingListItem ToListItem(GuidanceMeeting item) => new(
        item.Id, item.TeamId, item.Team.Name, item.Team.Topic?.Title ?? "Chưa chọn đề tài", item.Team.Semester.Name,
        item.RequestedBy.FullName, item.Team.Topic?.Lecturer.FullName ?? item.Team.Semester.Lecturer?.FullName ?? "Chưa phân công",
        item.StartsAt, item.EndsAt, item.Location, item.Agenda, item.MeetingNotes, item.NextSteps, item.ReviewNote,
        item.Status, item.CreatedAt, item.Events.OrderBy(entry => entry.CreatedAt)
            .Select(entry => new GuidanceMeetingEventListItem(entry.Action, entry.ToStatus, entry.Note,
                entry.CreatedAt, entry.Actor.FullName)).ToList(),
        !item.Team.Semester.IsActive || item.Team.Semester.IsArchived);

    private void SetPage(string title)
    {
        ViewData["Nav"] = "guidance-meetings";
        ViewData["Title"] = title;
        ViewData["Section"] = "Hướng dẫn đồ án";
    }
}
