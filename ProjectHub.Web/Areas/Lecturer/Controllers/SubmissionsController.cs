using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;

using System.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class SubmissionsController(AppDbContext db, IWebHostEnvironment environment, IPlagiarismService plagiarism) : Controller
{
    public async Task<IActionResult> Index(
        Guid? semesterId,
        string? major,
        string? cohort,
        string? period,
        string? courseName,
        Guid? courseClassId,
        Guid? teamId,
        Guid? milestoneId,
        string? status = null)
    {
        ViewData["Nav"] = "submissions";
        ViewData["Title"] = "Bài nộp tiến độ";
        ViewData["Section"] = "Đồ án học phần";
        var lecturerId = User.GetUserId();
        var activeTeams = await db.Teams.AsNoTracking()
            .Include(item => item.Topic)
            .Include(item => item.Members).ThenInclude(member => member.Student)
            .Include(item => item.Semester)
            .Where(item => item.Topic != null && item.Semester.Kind == SemesterKind.Capstone
                && item.Semester.IsActive && !item.Semester.IsArchived && !item.Semester.IsDeleted
                && (item.Topic.LecturerId == lecturerId || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == lecturerId)))
            .ToListAsync();
        ViewBag.MakeupTeams = activeTeams.Where(item => item.Topic!.LecturerId == lecturerId)
            .OrderBy(item => item.Name).Select(item => new LecturerMakeupTeamLink(item.Id, item.Name, item.Topic!.Title)).ToList();
        var managedSemesters = await db.Semesters.AsNoTracking()
            .Where(s => s.Kind == SemesterKind.Capstone && s.IsActive && !s.IsArchived && !s.IsDeleted
                && (s.LecturerId == lecturerId
                    || s.CourseClasses.Any(cc => cc.LecturerId == lecturerId)
                    || s.Topics.Any(t => t.LecturerId == lecturerId)
                    || db.SemesterStudentRecords.Any(r => r.SemesterId == s.Id && r.LecturerId == lecturerId)))
            .ToListAsync();
        var semesters = activeTeams.Select(item => item.Semester)
            .Concat(managedSemesters)
            .DistinctBy(item => item.Id)
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name).ToList();

        if (semesterId.HasValue)
        {
            var matchedSem = semesters.FirstOrDefault(s => s.Id == semesterId.Value);
            if (matchedSem is not null)
            {
                major ??= string.IsNullOrWhiteSpace(matchedSem.Major) ? "Chung" : matchedSem.Major;
                cohort ??= string.IsNullOrWhiteSpace(matchedSem.CohortName) ? "Chung" : matchedSem.CohortName;
                period ??= $"{matchedSem.AcademicYear} · {matchedSem.Name}";
                courseName ??= matchedSem.CourseName;
            }
        }

        ViewBag.Majors = semesters.Select(s => string.IsNullOrWhiteSpace(s.Major) ? "Chung" : s.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = semesters.Select(s => string.IsNullOrWhiteSpace(s.CohortName) ? "Chung" : s.CohortName).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = semesters.Select(s => $"{s.AcademicYear} · {s.Name}").Distinct().OrderByDescending(x => x).ToList();
        ViewBag.CourseNames = semesters.Select(s => s.CourseName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedCourseName = courseName;

        var filteredSemesters = semesters.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(major))
            filteredSemesters = filteredSemesters.Where(s => (string.IsNullOrWhiteSpace(s.Major) ? "Chung" : s.Major).Equals(major.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(cohort))
            filteredSemesters = filteredSemesters.Where(s => (string.IsNullOrWhiteSpace(s.CohortName) ? "Chung" : s.CohortName).Equals(cohort.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(period))
            filteredSemesters = filteredSemesters.Where(s => $"{s.AcademicYear} · {s.Name}".Equals(period.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(courseName))
            filteredSemesters = filteredSemesters.Where(s => s.CourseName.Equals(courseName.Trim(), StringComparison.OrdinalIgnoreCase));

        var matchedSemesters = filteredSemesters.ToList();
        var matchedSemesterIds = matchedSemesters.Select(s => s.Id).ToHashSet();
        var selectedSemester = matchedSemesters.Count == 1 ? matchedSemesters[0] : (semesterId.HasValue ? matchedSemesters.FirstOrDefault(s => s.Id == semesterId.Value) : matchedSemesters.FirstOrDefault());
        var effectiveSemesterId = selectedSemester?.Id;

        var accessibleClassIds = activeTeams.Where(team => matchedSemesterIds.Contains(team.SemesterId))
            .Select(team => team.Topic!.CourseClassId).OfType<Guid>().Distinct().ToList();
        List<CourseClass> classes = matchedSemesterIds.Count == 0 ? [] : await db.CourseClasses.AsNoTracking()
            .Where(item => matchedSemesterIds.Contains(item.SemesterId) && accessibleClassIds.Contains(item.Id))
            .OrderBy(item => item.Code).ToListAsync();
        if (courseClassId.HasValue && !classes.Any(item => item.Id == courseClassId)) courseClassId = null;

        var teamsInScope = activeTeams.Where(item => matchedSemesterIds.Contains(item.SemesterId)
            && (!courseClassId.HasValue || item.Topic!.CourseClassId == courseClassId)).ToList();
        if (teamId.HasValue && !teamsInScope.Any(item => item.Id == teamId)) teamId = null;

        var selectedTeams = teamsInScope.Where(item => !teamId.HasValue || item.Id == teamId.Value).ToList();

        ViewBag.CourseClasses = new SelectList(classes, "Id", "Name", courseClassId);
        var teamSelectItems = teamsInScope.OrderBy(t => t.Name)
            .Select(t => new { t.Id, Label = $"{t.Name} ({t.Topic?.Title ?? "—"})" })
            .ToList();
        ViewBag.Teams = new SelectList(teamSelectItems, "Id", "Label", teamId);
        ViewBag.SemesterId = effectiveSemesterId;
        ViewBag.CourseClassId = courseClassId;
        ViewBag.TeamId = teamId;

        List<Milestone> selectedMilestones = matchedSemesterIds.Count > 0
            ? await db.Milestones.AsNoTracking()
                .Where(item => matchedSemesterIds.Contains(item.SemesterId)
                    && (!courseClassId.HasValue || item.CourseClassId == null || item.CourseClassId == courseClassId.Value))
                .OrderBy(item => item.SortOrder).ToListAsync()
            : [];
        if (milestoneId.HasValue && !selectedMilestones.Any(item => item.Id == milestoneId)) milestoneId = null;
        ViewBag.Milestones = new SelectList(selectedMilestones, "Id", "Title", milestoneId);
        ViewBag.MilestoneId = milestoneId;
        var selectedTeamIds = selectedTeams.Select(item => item.Id).ToList();
        var items = await db.Submissions.AsNoTracking()
            .Include(item => item.Team).ThenInclude(item => item.Topic)
            .Include(item => item.Team).ThenInclude(item => item.Semester)
            .Include(item => item.Milestone)
            .Include(item => item.SubmittedBy)
            .Include(item => item.FeedbackBy)
            .Include(item => item.Comments).ThenInclude(item => item.Author)
            .Where(item => selectedTeamIds.Contains(item.TeamId) && (!milestoneId.HasValue || item.MilestoneId == milestoneId))
            .OrderByDescending(item => item.SubmittedAt)
            .ToListAsync();
        ViewBag.SubmittedCount = items.Count;
        ViewBag.LateCount = items.Count(item => item.IsLate);
        ViewBag.PendingReviewCount = items.Count(item => item.ReviewStatus == SubmissionReviewStatus.PendingReview);
        ViewBag.AcceptedCount = items.Count(item => item.ReviewStatus == SubmissionReviewStatus.Accepted);
        var filter = status?.Trim().ToLowerInvariant() switch
        {
            "late" => "late",
            "pending" => "pending",
            "revision" => "revision",
            "accepted" => "accepted",
            _ => "all"
        };
        ViewBag.SubmissionFilter = filter;
        var filteredItems = filter switch
        {
            "late" => items.Where(item => item.IsLate).ToList(),
            "pending" => items.Where(item => item.ReviewStatus == SubmissionReviewStatus.PendingReview).ToList(),
            "revision" => items.Where(item => item.ReviewStatus == SubmissionReviewStatus.RevisionRequested).ToList(),
            "accepted" => items.Where(item => item.ReviewStatus == SubmissionReviewStatus.Accepted).ToList(),
            _ => items
        };

        var now = DateTimeOffset.UtcNow;
        var milestones = selectedMilestones.Where(item => item.DueAt <= now.AddDays(14)
                && (!milestoneId.HasValue || item.Id == milestoneId.Value))
            .OrderBy(item => item.DueAt).ToList();
        var submittedMilestones = await db.Submissions.AsNoTracking().Where(item => selectedTeamIds.Contains(item.TeamId))
            .Select(item => new { item.TeamId, item.MilestoneId }).Distinct().ToListAsync();
        var submittedSet = submittedMilestones.Select(item => (item.TeamId, item.MilestoneId)).ToHashSet();
        ViewBag.MissingSubmissions = selectedTeams.SelectMany(team => milestones
                .Where(milestone => !submittedSet.Contains((team.Id, milestone.Id)))
                .Select(milestone => new LecturerSubmissionTask(team.Name, team.Topic!.Title, milestone.Title, milestone.DueAt,
                    milestone.DueAt < now, string.Join(", ", team.Members.Select(member => member.Student.FullName)))))
            .OrderBy(task => task.DueAt).ToList();

        var matrixMilestones = selectedMilestones.Select(item => new LecturerProgressMilestone(item.Id, item.Title,
            item.ProgressWeight ?? 0)).ToList();
        var specifiedTotal = matrixMilestones.Sum(item => item.Weight);
        var unspecifiedCount = matrixMilestones.Count(item => item.Weight <= 0);
        List<decimal> weights = matrixMilestones.Count == 0 ? [] : specifiedTotal <= 0
            ? matrixMilestones.Select(_ => 100m / matrixMilestones.Count).ToList()
            : unspecifiedCount == 0 || specifiedTotal >= 100m
                ? matrixMilestones.Select(item => item.Weight > 0 ? item.Weight / specifiedTotal * 100m : 0m).ToList()
                : matrixMilestones.Select(item => item.Weight > 0 ? item.Weight : (100m - specifiedTotal) / unspecifiedCount).ToList();
        matrixMilestones = matrixMilestones.Select((item, index) => item with { Weight = weights[index] }).ToList();
        var latestSubmissions = await db.Submissions.AsNoTracking().Where(item => selectedTeamIds.Contains(item.TeamId)
                && selectedMilestones.Select(milestone => milestone.Id).Contains(item.MilestoneId))
            .OrderByDescending(item => item.VersionNumber).ToListAsync();
        var latestByPair = latestSubmissions.GroupBy(item => (item.TeamId, item.MilestoneId))
            .ToDictionary(group => group.Key, group => group.First());
        var matrixRows = selectedTeams.Select(team =>
        {
            var cells = new List<LecturerProgressCell>();
            decimal completion = 0;
            for (var i = 0; i < matrixMilestones.Count; i++)
            {
                var milestone = matrixMilestones[i];
                if (!latestByPair.TryGetValue((team.Id, milestone.Id), out var submission))
                {
                    cells.Add(new LecturerProgressCell("missing", null, null));
                    continue;
                }
                var state = submission.ReviewStatus switch
                {
                    SubmissionReviewStatus.Accepted => "accepted",
                    SubmissionReviewStatus.RevisionRequested => "revision",
                    _ => submission.IsLate ? "late" : "pending"
                };
                if (state == "accepted") completion += milestone.Weight;
                var canPreview = !string.IsNullOrWhiteSpace(submission.StoredFileName)
                    && Path.GetExtension(submission.OriginalFileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
                cells.Add(new LecturerProgressCell(state, $"v{submission.VersionNumber}", canPreview ? submission.Id : null));
            }
            return new LecturerProgressRow(team.Name, team.Topic!.Title,
                string.Join(", ", team.Members.Select(member => member.Student.FullName)), completion, cells);
        }).ToList();
        ViewBag.ProgressMatrix = selectedSemester is null ? null : new LecturerProgressMatrix(selectedSemester.Name, matrixMilestones, matrixRows);
        return View(filteredItems);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMilestone(Guid semesterId, Guid? courseClassId, string title, string? description, DateTime dueAt, decimal? progressWeight, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var semester = await db.Semesters.FirstOrDefaultAsync(s => s.Id == semesterId
            && s.Kind == SemesterKind.Capstone && s.IsActive && !s.IsArchived && !s.IsDeleted
            && (s.LecturerId == lecturerId
                || s.CourseClasses.Any(cc => cc.LecturerId == lecturerId)
                || s.Topics.Any(t => t.LecturerId == lecturerId)
                || db.SemesterStudentRecords.Any(r => r.SemesterId == s.Id && r.LecturerId == lecturerId)), ct);

        if (semester is null)
        {
            TempData["Error"] = "Bạn không có quyền tạo mốc nộp cho đợt này hoặc đợt đã đóng.";
            return RedirectToAction(nameof(Index));
        }

        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 150)
        {
            TempData["Error"] = "Tên mốc nộp cần từ 2 đến 150 ký tự.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        if (progressWeight is < 0 or > 100)
        {
            TempData["Error"] = "Tỷ trọng tiến độ phải từ 0 đến 100%.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var nextOrder = (await db.Milestones.Where(m => m.SemesterId == semesterId)
            .MaxAsync(m => (int?)m.SortOrder, ct) ?? 0) + 1;
        var dueOffset = new DateTimeOffset(DateTime.SpecifyKind(dueAt, DateTimeKind.Local)).ToUniversalTime();

        if (courseClassId.HasValue && !await db.CourseClasses.AnyAsync(cc => cc.Id == courseClassId.Value && cc.SemesterId == semesterId, ct))
        {
            courseClassId = null;
        }

        var milestone = new Milestone
        {
            Id = Guid.NewGuid(),
            SemesterId = semesterId,
            CourseClassId = courseClassId,
            Title = title,
            Description = (description ?? string.Empty).Trim(),
            DueAt = dueOffset,
            SortOrder = nextOrder,
            ProgressWeight = progressWeight
        };
        db.Milestones.Add(milestone);

        var studentIds = await db.SemesterStudentRecords.AsNoTracking()
            .Where(r => r.SemesterId == semesterId
                && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId) || semester.LecturerId == lecturerId))
            .Select(r => r.StudentId)
            .Distinct()
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        foreach (var stuId in studentIds)
        {
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(),
                UserId = stuId,
                SemesterId = semesterId,
                Title = "Giảng viên tạo mốc nộp bài mới",
                Body = $"Mốc “{milestone.Title}” · Hạn nộp: {dueOffset.ToLocalTime():dd/MM/yyyy HH:mm}",
                Link = "/Student/Submissions",
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
        TempData["Status"] = $"Đã tạo mốc nộp “{milestone.Title}” và thông báo tới sinh viên.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendReminders(Guid semesterId, Guid? courseClassId, Guid? milestoneId, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var teams = await db.Teams.Include(item => item.Topic).Include(item => item.Members)
            .Where(item => item.SemesterId == semesterId && item.Topic != null && item.Semester.IsActive && !item.Semester.IsArchived
                && (item.Topic.LecturerId == lecturerId
                    || db.ReviewerAssignments.Any(assignment => assignment.TeamId == item.Id && assignment.ReviewerId == lecturerId))
                && (!courseClassId.HasValue || item.Topic.CourseClassId == courseClassId))
            .ToListAsync(ct);
        if (teams.Count == 0) return NotFound();
        var teamIds = teams.Select(item => item.Id).ToList();
        var milestones = await db.Milestones.Where(item => item.SemesterId == semesterId
                && item.DueAt <= DateTimeOffset.UtcNow.AddDays(14)
                && (!milestoneId.HasValue || item.Id == milestoneId))
            .OrderBy(item => item.DueAt).ToListAsync(ct);
        var submitted = (await db.Submissions.Where(item => teamIds.Contains(item.TeamId))
            .Select(item => new { item.TeamId, item.MilestoneId }).Distinct().ToListAsync(ct))
            .Select(item => (item.TeamId, item.MilestoneId)).ToHashSet();
        var now = DateTimeOffset.UtcNow;
        var recentCutoff = now.AddHours(-24);
        const string title = "Nhắc nộp bài theo mốc";
        var reminders = teams.SelectMany(team => milestones.Where(item => !submitted.Contains((team.Id, item.Id)))
            .SelectMany(milestone => team.Members.Select(member => (
                UserId: member.StudentId,
                Body: $"Nhóm {team.Name}: mốc {milestone.Title}, hạn {milestone.DueAt.ToLocalTime():dd/MM/yyyy HH:mm}.")))).ToList();
        var reminderUserIds = reminders.Select(item => item.UserId).Distinct().ToList();
        var sentKeys = new HashSet<(Guid UserId, string Body)>();
        if (reminderUserIds.Count > 0)
        {
            var recentlySent = await db.AppNotifications.AsNoTracking()
                .Where(item => reminderUserIds.Contains(item.UserId) && item.Title == title && item.CreatedAt >= recentCutoff)
                .Select(item => new { item.UserId, item.Body }).ToListAsync(ct);
            sentKeys = recentlySent.Select(item => (item.UserId, item.Body)).ToHashSet();
        }
        var sent = 0;
        foreach (var reminder in reminders)
        {
            if (!sentKeys.Add((reminder.UserId, reminder.Body))) continue;
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = reminder.UserId, SemesterId = semesterId,
                Title = title, Body = reminder.Body, Link = "/Student/Submissions", CreatedAt = now
            });
            sent++;
        }
        if (sent > 0) await db.SaveChangesAsync(ct);
        TempData["Status"] = sent == 0 ? "Không có bài thiếu cần nhắc, hoặc nhóm đã được nhắc trong 24 giờ qua."
            : $"Đã gửi {sent} lời nhắc qua thông báo trong hệ thống.";
        return RedirectToAction(nameof(Index), new { semesterId, courseClassId, milestoneId });
    }

    [HttpGet]
    public async Task<IActionResult> Makeup(Guid teamId, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var team = await db.Teams.AsNoTracking().Include(item => item.Topic).Include(item => item.Semester)
            .Include(item => item.Members).ThenInclude(member => member.Student)
            .FirstOrDefaultAsync(item => item.Id == teamId && item.Topic != null
                && item.Topic.LecturerId == lecturerId && item.Semester.IsActive && !item.Semester.IsArchived, ct);
        if (team is null) return NotFound();
        ViewData["Title"] = "Mở quyền nộp bù";
        ViewData["Section"] = "Bài nộp";
        ViewBag.Team = team;
        ViewBag.Milestones = await db.Milestones.AsNoTracking().Where(item => item.SemesterId == team.SemesterId)
            .OrderBy(item => item.SortOrder).ToListAsync(ct);
        ViewBag.Permissions = await db.SubmissionMakeupPermissions.AsNoTracking().Include(item => item.Student)
            .Include(item => item.Milestone).Where(item => item.Milestone.SemesterId == team.SemesterId
                && team.Members.Select(member => member.StudentId).Contains(item.StudentId))
            .OrderByDescending(item => item.ClosesAt).ToListAsync(ct);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenMakeup(Guid teamId, Guid studentId, Guid milestoneId,
        DateTimeOffset closesAt, string reason, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        var team = await db.Teams.Include(item => item.Topic).Include(item => item.Semester).Include(item => item.Members)
            .FirstOrDefaultAsync(item => item.Id == teamId && item.Topic != null
                && item.Topic.LecturerId == lecturerId && item.Semester.IsActive && !item.Semester.IsArchived, ct);
        var milestone = team is null ? null : await db.Milestones.FirstOrDefaultAsync(item => item.Id == milestoneId
            && item.SemesterId == team.SemesterId, ct);
        if (team is null || milestone is null || !team.Members.Any(item => item.StudentId == studentId)) return NotFound();
        var now = DateTimeOffset.UtcNow;
        if (closesAt <= now || closesAt > now.AddDays(30) || string.IsNullOrWhiteSpace(reason)
            || reason.Trim().Length < 5 || reason.Trim().Length > 1200)
        {
            TempData["Error"] = "Chọn hạn nộp trong 30 ngày tới và ghi lý do từ 5 đến 1.200 ký tự.";
            return RedirectToAction(nameof(Makeup), new { teamId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var permission = await db.SubmissionMakeupPermissions.FirstOrDefaultAsync(item => item.MilestoneId == milestoneId
            && item.StudentId == studentId, ct);
        if (permission is null)
        {
            permission = new SubmissionMakeupPermission
            {
                Id = Guid.NewGuid(), MilestoneId = milestoneId, StudentId = studentId,
                GrantedById = lecturerId, OpensAt = now, ClosesAt = closesAt,
                Reason = reason.Trim(), CreatedAt = now
            };
            db.SubmissionMakeupPermissions.Add(permission);
        }
        else
        {
            permission.GrantedById = lecturerId;
            permission.OpensAt = now;
            permission.ClosesAt = closesAt;
            permission.Reason = reason.Trim();
            permission.CreatedAt = now;
        }
        db.AddAuditLog(this, "Mở quyền nộp bù", "SubmissionMakeupPermission", permission.Id.ToString(),
            $"Nhóm={team.Name}; sinh viên={studentId}; mốc={milestone.Title}; hạn={closesAt:O}; lý do={reason.Trim()}");
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = studentId, SemesterId = team.SemesterId,
            Title = "Đã mở quyền nộp bù", Body = $"Mốc {milestone.Title}; hạn nộp {closesAt.ToLocalTime():dd/MM/yyyy HH:mm}. {reason.Trim()}",
            Link = "/Student/Submissions/Create", CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = "Đã mở quyền nộp bù và thông báo cho sinh viên.";
        return RedirectToAction(nameof(Makeup), new { teamId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckPlagiarism(Guid id, CancellationToken ct)
    {
        if (!environment.IsDevelopment()) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        var lecturerId = User.GetUserId();
        var item = await db.Submissions.Include(row => row.Team).ThenInclude(row => row.Topic)
            .Include(row => row.Team).ThenInclude(row => row.Semester)
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (item?.Team.Topic is null) return NotFound();
        var canReview = item.Team.Topic.LecturerId == lecturerId
            || await db.ReviewerAssignments.AnyAsync(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId, ct);
        if (!canReview) return Forbid();
        if (!item.Team.Semester.IsActive || item.Team.Semester.IsArchived) return Conflict();
        if (string.IsNullOrWhiteSpace(item.StoredFileName)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(item.StoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        await using var stream = System.IO.File.OpenRead(path);
        var result = await plagiarism.CheckAsync(stream, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Semesters.AnyAsync(semester => semester.Id == item.Team.SemesterId && semester.IsActive && !semester.IsArchived, ct))
        {
            await transaction.RollbackAsync(ct);
            return Conflict();
        }
        item.SimilarityPercent = result.SimilarityPercent;
        item.PlagiarismCheckedAt = result.CheckedAt;
        item.PlagiarismProvider = result.Provider;
        db.AddAuditLog(this, "Kiểm tra trùng lặp mô phỏng", "Submission", item.Id.ToString(),
            $"Tỷ lệ={result.SimilarityPercent:0.00}%; nguồn={result.Provider}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Status"] = $"Kết quả mô phỏng: {result.SimilarityPercent:0.00}% trùng lặp. Kết quả này không phải kiểm tra đạo văn chính thức.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, string feedback, SubmissionReviewStatus decision,
        DateTimeOffset? resubmissionDeadline, decimal? progressScore, CancellationToken cancellationToken)
    {
        if (progressScore is < 0 or > 10)
        {
            TempData["Error"] = "Điểm tiến độ phải từ 0 đến 10.";
            return RedirectToAction(nameof(Index));
        }
        if (decision is not (SubmissionReviewStatus.Accepted or SubmissionReviewStatus.RevisionRequested)
            || string.IsNullOrWhiteSpace(feedback) || feedback.Trim().Length > 2000)
        {
            TempData["Error"] = "Chọn kết quả duyệt và nhập nhận xét tối đa 2.000 ký tự.";
            return RedirectToAction(nameof(Index));
        }
        var now = DateTimeOffset.UtcNow;
        if (decision == SubmissionReviewStatus.RevisionRequested
            && (!resubmissionDeadline.HasValue || resubmissionDeadline.Value <= now || resubmissionDeadline.Value > now.AddDays(30)))
        {
            TempData["Error"] = "Hạn nộp lại phải nằm trong 30 ngày tới.";
            return RedirectToAction(nameof(Index));
        }

        var lecturerId = User.GetUserId();
        var item = await db.Submissions
            .Include(row => row.Team).ThenInclude(row => row.Topic)
            .Include(row => row.Team).ThenInclude(row => row.Semester)
            .Include(row => row.Team).ThenInclude(row => row.Members)
            .Include(row => row.Milestone)
            .FirstOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (item?.Team.Topic is null)
            return NotFound();
        if (!item.Team.Semester.IsActive || item.Team.Semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể sửa nhận xét bài nộp.";
            return RedirectToAction(nameof(Index));
        }

        var isAdvisor = item.Team.Topic.LecturerId == lecturerId;
        var isReviewer = await db.ReviewerAssignments.AnyAsync(
            assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId,
            cancellationToken);
        if (!isAdvisor && !isReviewer)
            return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.Semesters.AnyAsync(semester => semester.Id == item.Team.SemesterId && semester.IsActive && !semester.IsArchived, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            TempData["Error"] = "Đợt đã đóng hoặc lưu trữ; không thể sửa nhận xét bài nộp.";
            return RedirectToAction(nameof(Index));
        }

        item.Feedback = feedback.Trim();
        item.ProgressScore = progressScore;
        item.FeedbackById = lecturerId;
        item.FeedbackAt = now;
        item.ReviewStatus = decision;
        if (decision == SubmissionReviewStatus.RevisionRequested && resubmissionDeadline is DateTimeOffset deadline)
        {
            foreach (var member in item.Team.Members)
            {
                var permission = await db.SubmissionMakeupPermissions.FirstOrDefaultAsync(row => row.MilestoneId == item.MilestoneId
                    && row.StudentId == member.StudentId, cancellationToken);
                if (permission is null)
                {
                    permission = new SubmissionMakeupPermission
                    {
                        Id = Guid.NewGuid(), MilestoneId = item.MilestoneId, StudentId = member.StudentId,
                        GrantedById = lecturerId, OpensAt = now, ClosesAt = deadline, Reason = feedback.Trim(), CreatedAt = now
                    };
                    db.SubmissionMakeupPermissions.Add(permission);
                }
                else
                {
                    permission.GrantedById = lecturerId;
                    permission.OpensAt = now;
                    permission.ClosesAt = deadline;
                    permission.Reason = feedback.Trim();
                    permission.CreatedAt = now;
                }
            }
        }
        db.AddAuditLog(this, decision == SubmissionReviewStatus.Accepted ? "Duyệt đạt bài nộp" : "Yêu cầu nộp lại bài",
            "Submission", item.Id.ToString(),
            $"Nhóm={item.Team.Name}; mốc={item.MilestoneId}; phiên bản={item.VersionNumber}; vai trò={(isAdvisor ? "hướng dẫn" : "phản biện")}; hạn nộp lại={resubmissionDeadline:O}");
        foreach (var member in item.Team.Members)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = member.StudentId, SemesterId = item.Team.SemesterId,
                Title = decision == SubmissionReviewStatus.Accepted ? "Bài nộp đã được duyệt đạt" : "Bài nộp cần chỉnh sửa",
                Body = decision == SubmissionReviewStatus.Accepted
                    ? $"Mốc {item.Milestone.Title}, phiên bản {item.VersionNumber}: {feedback.Trim()}"
                    : $"Mốc {item.Milestone.Title}, phiên bản {item.VersionNumber}. Hạn nộp lại {resubmissionDeadline!.Value.ToLocalTime():dd/MM/yyyy HH:mm}. {feedback.Trim()}",
                Link = "/Student/Submissions", CreatedAt = item.FeedbackAt.Value
            });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = decision == SubmissionReviewStatus.Accepted
            ? "Đã duyệt đạt và thông báo cho nhóm."
            : "Đã yêu cầu nộp lại, mở quyền nộp bù và thông báo hạn mới cho nhóm.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Download(Guid id)
    {
        var lecturerId = User.GetUserId();
        var item = await db.Submissions
            .Include(row => row.Team).ThenInclude(row => row.Topic)
            .FirstOrDefaultAsync(row => row.Id == id);
        if (item is null || item.Team.Topic is null)
            return NotFound();
        var isAdvisor = item.Team.Topic.LecturerId == lecturerId;
        var isReviewer = await db.ReviewerAssignments.AnyAsync(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId);
        if (!isAdvisor && !isReviewer)
            return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(item.StoredFileName));
        if (!System.IO.File.Exists(path))
            return NotFound();
        return PhysicalFile(path, "application/octet-stream", item.OriginalFileName);
    }

    public async Task<IActionResult> Preview(Guid id)
    {
        var lecturerId = User.GetUserId();
        var item = await db.Submissions.AsNoTracking()
            .Include(row => row.Team).ThenInclude(row => row.Topic)
            .FirstOrDefaultAsync(row => row.Id == id);
        if (item?.Team.Topic is null)
            return NotFound();
        var isAdvisor = item.Team.Topic.LecturerId == lecturerId;
        var isReviewer = await db.ReviewerAssignments.AnyAsync(assignment => assignment.TeamId == item.TeamId && assignment.ReviewerId == lecturerId);
        if (!isAdvisor && !isReviewer)
            return NotFound();
        if (!Path.GetExtension(item.OriginalFileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Xem trước trực tiếp chỉ hỗ trợ PDF. Hãy tải tệp xuống để mở.");

        if (string.IsNullOrWhiteSpace(item.StoredFileName)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "submissions", Path.GetFileName(item.StoredFileName));
        if (!System.IO.File.Exists(path))
            return NotFound();
        return File(System.IO.File.OpenRead(path), "application/pdf", enableRangeProcessing: true);
    }
}
