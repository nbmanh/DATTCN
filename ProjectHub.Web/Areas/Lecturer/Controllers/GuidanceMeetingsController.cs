using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class GuidanceMeetingsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        SetPage();
        var lecturerId = User.GetUserId();
        var meetings = await db.GuidanceMeetings.AsNoTracking()
            .Where(item => item.Team.Topic != null && item.Team.Topic.LecturerId == lecturerId
                || item.Team.Semester.LecturerId == lecturerId)
            .Include(item => item.Team).ThenInclude(item => item.Topic).ThenInclude(item => item!.Lecturer)
            .Include(item => item.Team).ThenInclude(item => item.Semester).ThenInclude(item => item.Lecturer)
            .Include(item => item.RequestedBy)
            .Include(item => item.Events).ThenInclude(item => item.Actor)
            .OrderBy(item => item.Status == GuidanceMeetingStatus.Proposed ? 0
                : item.Status == GuidanceMeetingStatus.LogSubmitted ? 1 : 2)
            .ThenBy(item => item.StartsAt)
            .ToListAsync(cancellationToken);
        return View(meetings.Select(ToListItem).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(Guid id, GuidanceMeetingDecisionViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id || model.Status is not (GuidanceMeetingStatus.Confirmed or GuidanceMeetingStatus.NeedsReschedule or GuidanceMeetingStatus.Declined)
            || !ModelState.IsValid)
        {
            TempData["Error"] = "Kiểm tra lại phản hồi lịch hẹn.";
            return RedirectToAction(nameof(Index));
        }

        var meeting = await LoadAuthorizedMeetingAsync(id, User.GetUserId(), cancellationToken);
        if (meeting is null) return NotFound();
        if (!meeting.Team.Semester.IsActive || meeting.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; lịch hướng dẫn chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (meeting.Status != GuidanceMeetingStatus.Proposed)
        {
            TempData["Error"] = "Lịch hẹn này đã được giảng viên xử lý.";
            return RedirectToAction(nameof(Index));
        }
        if (model.Status == GuidanceMeetingStatus.Confirmed && meeting.StartsAt <= DateTimeOffset.UtcNow)
        {
            TempData["Error"] = "Thời gian đề xuất đã qua. Hãy đề nghị nhóm chọn lịch mới.";
            return RedirectToAction(nameof(Index));
        }

        var previous = meeting.Status;
        var now = DateTimeOffset.UtcNow;
        meeting.Status = model.Status;
        meeting.ReviewedById = User.GetUserId();
        meeting.ReviewedAt = now;
        meeting.ReviewNote = model.Note.Trim();
        meeting.Events.Add(NewEvent(meeting.Id, meeting.ReviewedById.Value, model.Status switch
        {
            GuidanceMeetingStatus.Confirmed => "Xác nhận lịch hướng dẫn",
            GuidanceMeetingStatus.NeedsReschedule => "Đề nghị đổi lịch",
            _ => "Không thể sắp xếp lịch"
        }, previous, meeting.Status, meeting.ReviewNote, now));
        await NotifyStudentsAsync(meeting.TeamId, model.Status switch
        {
            GuidanceMeetingStatus.Confirmed => "Giảng viên đã xác nhận lịch hướng dẫn",
            GuidanceMeetingStatus.NeedsReschedule => "Giảng viên đề nghị đổi lịch hướng dẫn",
            _ => "Giảng viên chưa thể sắp xếp lịch hướng dẫn"
        }, meeting.ReviewNote, $"/Student/GuidanceMeetings#{meeting.Id}", cancellationToken);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Lịch hẹn vừa được cập nhật. Hãy tải lại trang.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = model.Status switch
        {
            GuidanceMeetingStatus.Confirmed => "Đã xác nhận lịch hẹn.",
            GuidanceMeetingStatus.NeedsReschedule => "Đã đề nghị nhóm chọn khung giờ khác.",
            _ => "Đã phản hồi lịch hẹn."
        };
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmLog(Guid id, string? note, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(note) || note.Trim().Length < 5 || note.Trim().Length > 1200)
        {
            TempData["Error"] = "Nhập xác nhận của giảng viên (từ 5 đến 1.200 ký tự).";
            return RedirectToAction(nameof(Index));
        }
        var meeting = await LoadAuthorizedMeetingAsync(id, User.GetUserId(), cancellationToken);
        if (meeting is null) return NotFound();
        if (!meeting.Team.Semester.IsActive || meeting.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; nhật ký hướng dẫn chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (meeting.Status != GuidanceMeetingStatus.LogSubmitted)
        {
            TempData["Error"] = "Buổi hướng dẫn chưa có nhật ký chờ xác nhận.";
            return RedirectToAction(nameof(Index));
        }

        var previous = meeting.Status;
        var now = DateTimeOffset.UtcNow;
        meeting.Status = GuidanceMeetingStatus.Completed;
        meeting.ReviewedById = User.GetUserId();
        meeting.ReviewedAt = now;
        meeting.ReviewNote = note.Trim();
        meeting.Events.Add(NewEvent(meeting.Id, meeting.ReviewedById.Value, "Xác nhận nhật ký hướng dẫn", previous, meeting.Status, meeting.ReviewNote, now));
        await NotifyStudentsAsync(meeting.TeamId, "Nhật ký hướng dẫn đã được xác nhận", meeting.ReviewNote,
            $"/Student/GuidanceMeetings#{meeting.Id}", cancellationToken);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Nhật ký vừa được cập nhật. Hãy tải lại trang.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã xác nhận nhật ký buổi hướng dẫn.";
        return RedirectToAction(nameof(Index));
    }

    private Task<GuidanceMeeting?> LoadAuthorizedMeetingAsync(Guid id, Guid lecturerId, CancellationToken cancellationToken) =>
        db.GuidanceMeetings.Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Team).ThenInclude(item => item.Semester)
            .Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id && (item.Team.Topic != null && item.Team.Topic.LecturerId == lecturerId
                || item.Team.Semester.LecturerId == lecturerId), cancellationToken);

    private async Task NotifyStudentsAsync(Guid teamId, string title, string body, string link, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var semesterId = await db.Teams.Where(item => item.Id == teamId)
            .Select(item => item.SemesterId).FirstAsync(cancellationToken);
        var studentIds = await db.TeamMembers.Where(item => item.TeamId == teamId)
            .Select(item => item.StudentId).ToListAsync(cancellationToken);
        foreach (var studentId in studentIds)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = studentId, Title = title,
                SemesterId = semesterId,
                Body = body, Link = link, CreatedAt = now
            });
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

    private void SetPage()
    {
        ViewData["Nav"] = "guidance-meetings";
        ViewData["Title"] = "Lịch hướng dẫn";
        ViewData["Section"] = "Hướng dẫn đồ án";
    }
}
