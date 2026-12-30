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
    public sealed record AssignedStudentItem(Guid StudentId, string FullName, string StudentCode);

    public sealed record AssignedTeamOption(
        Guid Id,
        string Name,
        string Major,
        string Cohort,
        string Period,
        string SemesterName,
        string CourseName,
        string TopicTitle,
        string MembersSummary,
        bool IsWritable,
        List<AssignedStudentItem> Members
    );

    public async Task<IActionResult> Index(
        string? major,
        string? cohort,
        string? period,
        string? projectType,
        Guid? teamId,
        string? status,
        CancellationToken cancellationToken)
    {
        SetPage();
        var lecturerId = User.GetUserId();

        var assignedTeams = await db.Teams.AsNoTracking()
            .Include(t => t.Semester)
            .Include(t => t.Topic)
            .Include(t => t.Members).ThenInclude(m => m.Student)
            .Where(t => t.Semester.Kind == SemesterKind.Capstone
                && (t.Semester.CourseName.Contains("chuyên ngành")
                    || t.Semester.CourseName.Contains("tốt nghiệp")
                    || t.Semester.CourseName.Contains("thực tập"))
                && ((t.Topic != null && t.Topic.LecturerId == lecturerId)
                    || t.Semester.LecturerId == lecturerId
                    || t.Members.Any(m => db.SemesterStudentRecords.Any(r =>
                        r.SemesterId == t.SemesterId && r.StudentId == m.StudentId
                        && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId))))))
            .OrderByDescending(t => t.Semester.IsActive && !t.Semester.IsArchived)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        var allTeamOptions = assignedTeams
            .GroupBy(t => t.SemesterId)
            .Select(g =>
            {
                var t = g.First();
                var allMembers = g.SelectMany(x => x.Members)
                    .GroupBy(m => m.StudentId)
                    .Select(mg => mg.First().Student)
                    .Select(s => new AssignedStudentItem(s.Id, s.FullName, s.StudentCode ?? s.UserName ?? ""))
                    .OrderBy(s => s.FullName)
                    .ToList();
                return new AssignedTeamOption(
                    t.Id,
                    $"Nhóm {t.Semester.CourseName}",
                    string.IsNullOrWhiteSpace(t.Semester.Major) ? "Chung" : t.Semester.Major,
                    string.IsNullOrWhiteSpace(t.Semester.CohortName) ? "Chung" : t.Semester.CohortName,
                    t.Semester.AcademicYear + " · " + t.Semester.Name,
                    t.Semester.Name,
                    string.IsNullOrWhiteSpace(t.Semester.CourseName) ? "Đồ án" : t.Semester.CourseName,
                    t.Topic?.Title ?? "Chung theo học phần",
                    allMembers.Count == 0 ? "Chưa có thành viên" : string.Join(", ", allMembers.Select(s => s.FullName)),
                    t.Semester.IsActive && !t.Semester.IsArchived,
                    allMembers
                );
            }).ToList();

        ViewBag.Majors = allTeamOptions.Select(x => x.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allTeamOptions.Select(x => x.Cohort).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allTeamOptions.Select(x => x.Period).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.ProjectTypes = allTeamOptions.Select(x => x.CourseName).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedProjectType = projectType;
        ViewBag.SelectedTeamId = teamId;
        ViewBag.SelectedStatus = status;

        var filteredTeams = allTeamOptions.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(major))
            filteredTeams = filteredTeams.Where(x => x.Major.Equals(major.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(cohort))
            filteredTeams = filteredTeams.Where(x => x.Cohort.Equals(cohort.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(period))
            filteredTeams = filteredTeams.Where(x => x.Period.Equals(period.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(projectType))
            filteredTeams = filteredTeams.Where(x => x.CourseName.Equals(projectType.Trim(), StringComparison.OrdinalIgnoreCase));

        var filteredTeamList = filteredTeams.ToList();
        var filteredTeamIds = filteredTeamList.Select(t => t.Id).ToList();

        var meetingsQuery = db.GuidanceMeetings.AsNoTracking()
            .Where(item => filteredTeamIds.Contains(item.TeamId));

        if (teamId.HasValue)
            meetingsQuery = meetingsQuery.Where(item => item.TeamId == teamId.Value);

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<GuidanceMeetingStatus>(status, out var parsedStatus))
            meetingsQuery = meetingsQuery.Where(item => item.Status == parsedStatus);

        var meetings = await meetingsQuery
            .Include(item => item.Team).ThenInclude(item => item.Topic).ThenInclude(item => item!.Lecturer)
            .Include(item => item.Team).ThenInclude(item => item.Semester).ThenInclude(item => item.Lecturer)
            .Include(item => item.RequestedBy)
            .Include(item => item.Events).ThenInclude(item => item.Actor)
            .OrderBy(item => item.Status == GuidanceMeetingStatus.Proposed ? 0
                : item.Status == GuidanceMeetingStatus.LogSubmitted ? 1 : 2)
            .ThenBy(item => item.StartsAt)
            .ToListAsync(cancellationToken);

        var ungroupedRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.Semester)
            .Include(r => r.Student)
            .Include(r => r.CourseClass)
            .Where(r => r.Semester.Kind == SemesterKind.Capstone && r.Semester.IsActive && !r.Semester.IsArchived
                && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId) || r.Semester.LecturerId == lecturerId)
                && !db.TeamMembers.Any(tm => tm.SemesterId == r.SemesterId && tm.StudentId == r.StudentId))
            .OrderBy(r => r.Student.FullName)
            .ToListAsync(cancellationToken);

        ViewBag.AssignedTeams = filteredTeamList;
        ViewBag.AllWritableTeams = allTeamOptions.Where(t => t.IsWritable).ToList();
        ViewBag.UngroupedStudents = ungroupedRecords.Select(r => new
        {
            Key = $"student:{r.SemesterId}:{r.StudentId}",
            Label = $"{r.Student.FullName} · {r.Semester.CourseName} ({r.Semester.AcademicYear} · {r.Semester.Name}) [Cá nhân chưa lập nhóm]"
        }).ToList();
        ViewBag.TeamMembersMap = assignedTeams.ToDictionary(
            t => t.Id,
            t => t.Members.Count == 0 ? "Chưa có thành viên" : string.Join(", ", t.Members.Select(m => m.Student.FullName)));

        return View(meetings.Select(ToListItem).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateForTeam(
        Guid? teamId,
        string? targetKey,
        string meetingFormat,
        DateTime startsAt,
        DateTime endsAt,
        string location,
        string agenda,
        string? preparationNotes,
        CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        Team? team = null;

        if (!string.IsNullOrWhiteSpace(targetKey) && targetKey.StartsWith("student:", StringComparison.Ordinal))
        {
            var parts = targetKey.Split(':');
            if (parts.Length == 3 && Guid.TryParse(parts[1], out var semId) && Guid.TryParse(parts[2], out var stuId))
            {
                var record = await db.SemesterStudentRecords
                    .Include(r => r.Semester)
                    .Include(r => r.Student)
                    .Include(r => r.CourseClass)
                    .FirstOrDefaultAsync(r => r.SemesterId == semId && r.StudentId == stuId
                        && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId) || r.Semester.LecturerId == lecturerId), cancellationToken);

                if (record is not null && record.Semester.IsActive && !record.Semester.IsArchived)
                {
                    var existingMember = await db.TeamMembers.Include(m => m.Team).ThenInclude(t => t.Semester)
                        .Include(m => m.Team).ThenInclude(t => t.Members)
                        .FirstOrDefaultAsync(m => m.SemesterId == semId && m.StudentId == stuId, cancellationToken);
                    if (existingMember?.Team != null)
                    {
                        team = existingMember.Team;
                    }
                    else
                    {
                        team = new Team
                        {
                            Id = Guid.NewGuid(),
                            SemesterId = semId,
                            Name = $"Cá nhân · {record.Student.FullName}",
                            LeaderId = stuId,
                            InviteCode = InviteCodes.New(),
                            CreatedAt = DateTimeOffset.UtcNow,
                            FormationMode = TeamFormationMode.LecturerManual,
                            Semester = record.Semester
                        };
                        team.Members.Add(new TeamMember { TeamId = team.Id, SemesterId = semId, StudentId = stuId, JoinedAt = DateTimeOffset.UtcNow });
                        db.Teams.Add(team);
                    }
                }
            }
        }
        else
        {
            var resolvedTeamId = teamId ?? (Guid.TryParse(targetKey?.Replace("team:", ""), out var parsedId) ? parsedId : Guid.Empty);
            team = await db.Teams
                .Include(t => t.Semester)
                .Include(t => t.Topic)
                .Include(t => t.Members)
                .FirstOrDefaultAsync(t => t.Id == resolvedTeamId && ((t.Topic != null && t.Topic.LecturerId == lecturerId)
                    || t.Semester.LecturerId == lecturerId
                    || t.Members.Any(m => db.SemesterStudentRecords.Any(r =>
                        r.SemesterId == t.SemesterId && r.StudentId == m.StudentId
                        && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId))))), cancellationToken);
        }

        if (team is null)
        {
            TempData["Error"] = "Không tìm thấy nhóm hoặc sinh viên được phân công.";
            return RedirectToAction(nameof(Index));
        }

        var resolvedId = team.Id;

        if (!team.Semester.IsActive || team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; không thể tạo lịch hướng dẫn mới.";
            return RedirectToAction(nameof(Index), new { teamId = resolvedId });
        }

        if (string.IsNullOrWhiteSpace(location) || location.Trim().Length < 2 || location.Trim().Length > 160)
        {
            TempData["Error"] = "Vui lòng nhập địa điểm, phòng họp hoặc đường dẫn trực tuyến (từ 2 đến 160 ký tự).";
            return RedirectToAction(nameof(Index), new { teamId = resolvedId });
        }

        if (string.IsNullOrWhiteSpace(agenda) || agenda.Trim().Length < 3 || agenda.Trim().Length > 1000)
        {
            TempData["Error"] = "Vui lòng nhập nội dung buổi hướng dẫn (từ 3 đến 1.000 ký tự).";
            return RedirectToAction(nameof(Index), new { teamId = resolvedId });
        }

        var startOffset = new DateTimeOffset(DateTime.SpecifyKind(startsAt, DateTimeKind.Local));
        var endOffset = new DateTimeOffset(DateTime.SpecifyKind(endsAt, DateTimeKind.Local));
        if (endOffset <= startOffset)
        {
            TempData["Error"] = "Thời gian kết thúc phải sau thời gian bắt đầu.";
            return RedirectToAction(nameof(Index), new { teamId = resolvedId });
        }

        var formatLabel = meetingFormat == "Online" ? "Trực tuyến" : "Trực tiếp";
        var formattedLocation = $"[{formatLabel}] {location.Trim()}";
        var fullAgenda = string.IsNullOrWhiteSpace(preparationNotes)
            ? agenda.Trim()
            : $"{agenda.Trim()}\nYêu cầu chuẩn bị: {preparationNotes.Trim()}";
        if (fullAgenda.Length > 1200)
            fullAgenda = fullAgenda[..1200];

        var now = DateTimeOffset.UtcNow;
        var meeting = new GuidanceMeeting
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            RequestedById = lecturerId,
            StartsAt = startOffset.ToUniversalTime(),
            EndsAt = endOffset.ToUniversalTime(),
            Location = formattedLocation,
            Agenda = fullAgenda,
            Status = GuidanceMeetingStatus.Confirmed,
            ReviewedById = lecturerId,
            ReviewedAt = now,
            ReviewNote = "Lịch hướng dẫn chung của nhóm do giảng viên tạo.",
            CreatedAt = now
        };
        meeting.Events.Add(NewEvent(meeting.Id, lecturerId, "Tạo lịch hướng dẫn chung cho nhóm", null, GuidanceMeetingStatus.Confirmed, meeting.Agenda, now));
        db.GuidanceMeetings.Add(meeting);

        await NotifyStudentsAsync(
            team.Id,
            $"Lịch hướng dẫn chung cho nhóm {team.Name}",
            $"{startOffset:dd/MM/yyyy HH:mm} – {endOffset:HH:mm} · {formattedLocation}: {agenda.Trim()}",
            $"/Student/GuidanceMeetings#{meeting.Id}",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã tạo lịch hướng dẫn chung cho nhóm {team.Name} và thông báo tới toàn bộ thành viên.";
        return RedirectToAction(nameof(Index), new { teamId = resolvedId });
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
            .Include(item => item.Team).ThenInclude(item => item.Members)
            .Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id && ((item.Team.Topic != null && item.Team.Topic.LecturerId == lecturerId)
                || item.Team.Semester.LecturerId == lecturerId
                || item.Team.Members.Any(m => db.SemesterStudentRecords.Any(r =>
                    r.SemesterId == item.Team.SemesterId && r.StudentId == m.StudentId
                    && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId))))), cancellationToken);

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
        ViewData["Section"] = "Lịch hướng dẫn";
    }
}
