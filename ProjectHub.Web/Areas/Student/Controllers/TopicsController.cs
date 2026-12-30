using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Roles = "Student")]
public sealed class TopicsController(AppDbContext db, ITopicRegistrationService registration, SemesterEligibilityService eligibility, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(Guid? periodId, Guid? semesterId, int topicPage = 1, int proposalPage = 1, CancellationToken cancellationToken = default)
    {
        ViewData["Nav"] = "topics";
        ViewData["Title"] = "Kho đề tài";
        ViewData["Section"] = "Kho đề tài";
        var studentId = User.GetUserId();
        var studentUser = await db.Users.AsNoTracking()
            .Include(u => u.StudentProfile)
            .ThenInclude(sp => sp!.AcademicClass)
            .ThenInclude(ac => ac!.Parent)
            .FirstOrDefaultAsync(u => u.Id == studentId, cancellationToken);

        var studentDept = studentUser?.Department;
        var studentMajor = studentUser?.StudentProfile?.Major;
        var studentCohort = studentUser?.StudentProfile?.AcademicClass?.Parent?.Name;

        var activeSemestersQuery = db.Semesters.AsNoTracking().Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone);
        if (!string.IsNullOrWhiteSpace(studentDept))
            activeSemestersQuery = activeSemestersQuery.Where(item => string.IsNullOrEmpty(item.Department) || item.Department == studentDept);
        if (!string.IsNullOrWhiteSpace(studentMajor))
            activeSemestersQuery = activeSemestersQuery.Where(item => string.IsNullOrEmpty(item.Major) || item.Major == studentMajor
                || item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"));
        if (!string.IsNullOrWhiteSpace(studentCohort))
            activeSemestersQuery = activeSemestersQuery.Where(item => string.IsNullOrEmpty(item.CohortName) || item.CohortName.Contains(studentCohort)
                || item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"));

        var activeSemesters = await activeSemestersQuery
            .Select(item => new { item.Id, item.RegistrationOpensAt, item.RegistrationClosesAt }).ToListAsync(cancellationToken);

        var offeringsQuery = db.Semesters.AsNoTracking().Where(item => item.IsActive && !item.IsArchived
                && item.Kind == SemesterKind.Capstone && (!periodId.HasValue || item.AcademicPeriodId == periodId));
        if (!string.IsNullOrWhiteSpace(studentDept))
            offeringsQuery = offeringsQuery.Where(item => string.IsNullOrEmpty(item.Department) || item.Department == studentDept);
        if (!string.IsNullOrWhiteSpace(studentMajor))
            offeringsQuery = offeringsQuery.Where(item => string.IsNullOrEmpty(item.Major) || item.Major == studentMajor
                || item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"));
        if (!string.IsNullOrWhiteSpace(studentCohort))
            offeringsQuery = offeringsQuery.Where(item => string.IsNullOrEmpty(item.CohortName) || item.CohortName.Contains(studentCohort)
                || item.CourseName.Contains("Đồ án chuyên ngành") || item.CourseName.Contains("Đồ án thực tập"));

        var offerings = await offeringsQuery
            .OrderByDescending(item => item.AcademicYear).ThenByDescending(item => item.Name).ThenBy(item => item.CourseName).ThenBy(item => item.CohortName)
            .Select(item => new { item.Id, item.AcademicPeriodId, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(cancellationToken);

        if (!semesterId.HasValue && offerings.Count > 0)
        {
            semesterId = offerings[0].Id;
        }
        else if (semesterId.HasValue && offerings.All(item => item.Id != semesterId.Value))
        {
            semesterId = offerings.Count > 0 ? offerings[0].Id : null;
        }
        ViewBag.Periods = new SelectList(await db.AcademicPeriods.AsNoTracking().Where(period => period.IsActive
                && db.Semesters.Any(item => item.AcademicPeriodId == period.Id && item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone))
            .OrderByDescending(period => period.AcademicYear).ThenBy(period => period.Name)
            .Select(period => new { period.Id, Label = period.Name + " · " + period.AcademicYear }).ToListAsync(cancellationToken), "Id", "Label", periodId);
        ViewBag.Offerings = new SelectList(offerings, "Id", "Label", semesterId);
        ViewBag.SelectedPeriodId = periodId;
        ViewBag.SelectedSemesterId = semesterId;

        // Kiểm tra xem sinh viên có giảng viên hướng dẫn được phân công trong đợt này không
        var assignedRecord = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.Lecturer).Include(r => r.CourseClass)
            .FirstOrDefaultAsync(r => semesterId.HasValue && r.SemesterId == semesterId.Value && r.StudentId == studentId, cancellationToken);

        const int pageSize = 12;
        const int proposalPageSize = 10;
        var studentCourseClassId = assignedRecord?.CourseClassId;
        var topicsQuery = db.Topics.AsNoTracking()
            .Include(item => item.Lecturer)
            .Include(item => item.Semester)
            .Include(item => item.CourseClass)
            .Where(item => item.Semester.IsActive && !item.Semester.IsArchived && item.Semester.Kind == SemesterKind.Capstone && item.Status == TopicStatus.Open
                && (!periodId.HasValue || item.Semester.AcademicPeriodId == periodId)
                && (!semesterId.HasValue || item.SemesterId == semesterId)
                && (!studentCourseClassId.HasValue || item.CourseClassId == null || item.CourseClassId == studentCourseClassId.Value));

        if (assignedRecord?.Lecturer is not null && assignedRecord.LecturerId.HasValue)
        {
            ViewBag.AssignedAdvisorName = assignedRecord.Lecturer.FullName;
            ViewBag.AssignedAdvisorId = assignedRecord.LecturerId.Value;
            // Chỉ hiển thị và cho phép đăng ký đề tài của giảng viên hướng dẫn của mình
            topicsQuery = topicsQuery.Where(item => item.LecturerId == assignedRecord.LecturerId.Value);
        }
        if (studentCourseClassId.HasValue)
            topicsQuery = topicsQuery.Where(item => item.CourseClassId == studentCourseClassId.Value);

        topicsQuery = topicsQuery.OrderByDescending(item => item.Semester.AcademicYear).ThenByDescending(item => item.Semester.Name).ThenBy(item => item.Semester.CourseName).ThenBy(item => item.Semester.CohortName).ThenBy(item => item.Title);
        var topicCount = await topicsQuery.CountAsync(cancellationToken);
        var topicPageCount = Math.Max(1, (int)Math.Ceiling(topicCount / (double)pageSize));
        topicPage = Math.Clamp(topicPage, 1, topicPageCount);
        var topics = await topicsQuery.Skip((topicPage - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        foreach (var topic in topics) topic.MaxTeams = 1;
        var semesterIds = activeSemesters.Select(item => item.Id).ToArray();
        var teams = await db.Teams.AsNoTracking()
            .Where(item => semesterIds.Contains(item.SemesterId) && item.Members.Any(member => member.StudentId == studentId))
            .Select(item => new { item.SemesterId, item.LeaderId, item.TopicId })
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var states = activeSemesters.ToDictionary(semester => semester.Id, semester =>
        {
            var team = teams.FirstOrDefault(item => item.SemesterId == semester.Id);
            return new StudentTopicSemesterState(team?.LeaderId == studentId && team.TopicId is null
                    && now >= semester.RegistrationOpensAt && now <= semester.RegistrationClosesAt,
                team?.TopicId);
        });
        ViewBag.TopicStates = states;
        var proposalsQuery = db.Topics.AsNoTracking()
            .Where(item => item.ProposedByStudentId == studentId)
            .OrderByDescending(item => item.Semester.AcademicYear).ThenBy(item => item.Title)
            .Select(item => new StudentProposalListItem(item.Id, item.Title,
                item.Semester.AcademicYear + " · " + item.Semester.Name, item.Lecturer.FullName,
                item.Status, item.ReviewNote, item.Status == TopicStatus.RevisionRequested && item.Semester.IsActive && !item.Semester.IsArchived
                    && !db.Teams.Any(team => team.TopicId == item.Id)
                    && !db.MatchingAssignments.Any(assignment => assignment.TopicId == item.Id), item.ProposalStoredFileName != null))
            ;
        var proposalCount = await proposalsQuery.CountAsync(cancellationToken);
        var proposalPageCount = Math.Max(1, (int)Math.Ceiling(proposalCount / (double)proposalPageSize));
        proposalPage = Math.Clamp(proposalPage, 1, proposalPageCount);
        var proposals = await proposalsQuery.Skip((proposalPage - 1) * proposalPageSize).Take(proposalPageSize).ToListAsync(cancellationToken);
        return View(new StudentTopicsPageViewModel(topics, proposals, topicPage, topicPageCount, proposalPage, proposalPageCount));
    }

    [HttpGet]
    public async Task<IActionResult> Propose(Guid? semesterId, CancellationToken ct)
    {
        var available = await GetProposalSemestersAsync(ct);
        if (available.Count == 0) { TempData["Error"] = "Hiện chưa có môn nhận đề xuất hoặc tài khoản chưa đủ điều kiện."; return RedirectToAction(nameof(Index)); }
        await PopulateProposalSemestersAsync(available, semesterId);
        ViewData["Nav"] = "topics"; ViewData["Title"] = "Đăng ký đề tài"; ViewData["Section"] = "Đề tài";
        return View(new TopicFormViewModel { SemesterId = available.FirstOrDefault(item => item.Id == semesterId)?.Id ?? available[0].Id });
    }

    [HttpGet]
    public async Task<IActionResult> EditProposal(Guid id, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var topic = await db.Topics.AsNoTracking().Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id && item.ProposedByStudentId == studentId
                && item.Status == TopicStatus.RevisionRequested && item.Semester.IsActive && !item.Semester.IsArchived, ct);
        if (topic is null || await db.Teams.AnyAsync(team => team.TopicId == id, ct)
            || await db.MatchingAssignments.AnyAsync(assignment => assignment.TopicId == id, ct))
            return NotFound();

        ViewBag.Semester = topic.Semester;
        ViewBag.ReviewNote = topic.ReviewNote;
        ViewBag.ProposalFileName = topic.ProposalOriginalFileName;
        ViewData["Nav"] = "topics"; ViewData["Title"] = "Sửa đề xuất"; ViewData["Section"] = "Đề tài";
        return View("EditProposal", new TopicFormViewModel
        {
            Id = topic.Id, SemesterId = topic.SemesterId, Title = topic.Title, Description = topic.Description,
            Objectives = topic.Objectives, KnowledgeRequirements = topic.KnowledgeRequirements,
            Technologies = topic.Technologies, Field = topic.Field
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> EditProposal(Guid id, TopicFormViewModel model, IFormFile? proposalFile, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var topic = await db.Topics.Include(item => item.Semester)
            .FirstOrDefaultAsync(item => item.Id == id && item.ProposedByStudentId == studentId
                && item.Status == TopicStatus.RevisionRequested && item.Semester.IsActive && !item.Semester.IsArchived, ct);
        if (topic is null || await db.Teams.AnyAsync(team => team.TopicId == id, ct)
            || await db.MatchingAssignments.AnyAsync(assignment => assignment.TopicId == id, ct))
            return NotFound();

        model.Title = model.Title?.Trim() ?? "";
        model.Description = model.Description?.Trim() ?? "";
        model.Objectives = model.Objectives?.Trim() ?? "";
        model.KnowledgeRequirements = model.KnowledgeRequirements?.Trim() ?? "";
        model.Technologies = model.Technologies?.Trim() ?? "";
        model.Field = model.Field?.Trim() ?? "";
        if (model.Title.Length > 250 || string.IsNullOrWhiteSpace(model.Title)
            || model.Description.Length > 5000
            || model.Objectives.Length > 3000 || model.KnowledgeRequirements.Length > 3000
            || model.Technologies.Length > 1000 || model.Field.Length > 150)
            ModelState.AddModelError(string.Empty, "Kiểm tra các trường bắt buộc và độ dài nội dung đề tài.");
        if (proposalFile is not null && (!IsAllowedProposal(proposalFile)
            || !await UploadedFileValidator.HasExpectedContentAsync(proposalFile, ct)))
            ModelState.AddModelError("proposalFile", "Chỉ nhận file Word .doc hoặc .docx, tối đa 10 MB.");
        if (await db.Topics.AnyAsync(item => item.SemesterId == topic.SemesterId && item.Id != id
            && item.Title.ToLower() == model.Title.ToLower(), ct))
            ModelState.AddModelError(nameof(model.Title), "Đợt này đã có đề tài trùng tên.");

        if (!ModelState.IsValid)
        {
            ViewBag.Semester = topic.Semester; ViewBag.ReviewNote = topic.ReviewNote; ViewBag.ProposalFileName = topic.ProposalOriginalFileName;
            ViewData["Nav"] = "topics"; ViewData["Title"] = "Sửa đề xuất"; ViewData["Section"] = "Đề tài";
            model.Id = id; model.SemesterId = topic.SemesterId;
            return View("EditProposal", model);
        }

        var oldProposal = topic.ProposalStoredFileName;
        var newProposal = proposalFile is null ? oldProposal : await StoreProposalAsync(proposalFile, ct);
        topic.ProposalStoredFileName = newProposal;
        if (proposalFile is not null)
        {
            var originalName = Path.GetFileName(proposalFile.FileName);
            topic.ProposalOriginalFileName = originalName[..Math.Min(originalName.Length, 180)];
        }
        topic.Title = model.Title; topic.Description = model.Description; topic.Objectives = model.Objectives;
        topic.KnowledgeRequirements = model.KnowledgeRequirements; topic.Technologies = model.Technologies;
        topic.Field = model.Field; topic.Status = TopicStatus.Draft;
        var now = DateTimeOffset.UtcNow;
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = topic.LecturerId, SemesterId = topic.SemesterId,
            Title = "Đề xuất đã được cập nhật", Body = $"Sinh viên đã chỉnh sửa đề tài: {topic.Title}.",
            Link = "/Lecturer/Topics", CreatedAt = now
        });
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = studentId, Action = "Cập nhật đề tài theo yêu cầu chỉnh sửa",
            EntityType = "Topic", EntityId = topic.Id.ToString(),
            Details = $"Đợt={topic.Semester.Name}; tên đề tài={topic.Title}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = now
        });
        try { await db.SaveChangesAsync(ct); }
        catch { if (proposalFile is not null && newProposal is not null) DeleteProposal(newProposal); throw; }
        if (proposalFile is not null && oldProposal is not null) DeleteProposal(oldProposal);
        TempData["Status"] = "Đã cập nhật đề tài và gửi lại giảng viên xem xét.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Propose(TopicFormViewModel model, IFormFile? proposalFile, CancellationToken ct)
    {
        model.Title = model.Title?.Trim() ?? "";
        model.Description = model.Description?.Trim() ?? "";
        var currentTime = DateTimeOffset.UtcNow;
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == model.SemesterId && x.IsActive && !x.IsArchived
            && x.Kind == SemesterKind.Capstone && x.LecturerId != null
            && currentTime >= x.RegistrationOpensAt && currentTime <= x.RegistrationClosesAt, ct);
        if (semester is null || !await eligibility.IsEligibleAsync(User.GetUserId(), semester, ct))
            ModelState.AddModelError(nameof(model.SemesterId), "Môn này chưa mở đăng ký hoặc bạn chưa đủ điều kiện.");
        if (model.SemesterId == Guid.Empty)
            ModelState.AddModelError(nameof(model.SemesterId), "Chọn môn đồ án.");
        if (model.Description.Length > 5000)
            ModelState.AddModelError(nameof(model.Description), "Ý tưởng không vượt quá 5.000 ký tự.");
        if (proposalFile is not null && (!IsAllowedProposal(proposalFile)
            || !await UploadedFileValidator.HasExpectedContentAsync(proposalFile, ct)))
            ModelState.AddModelError("proposalFile", "Chỉ nhận file Word .doc hoặc .docx, tối đa 10 MB.");

        if (!ModelState.IsValid || semester?.LecturerId is null)
        {
            var available = await GetProposalSemestersAsync(ct);
            await PopulateProposalSemestersAsync(available, model.SemesterId);
            ViewData["Nav"] = "topics"; ViewData["Title"] = "Đăng ký đề tài"; ViewData["Section"] = "Đề tài";
            return View(model);
        }

        var studentId = User.GetUserId();
        var studentRoster = await db.SemesterStudentRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.SemesterId == semester.Id && r.StudentId == studentId, ct);
        var targetLecturerId = studentRoster?.LecturerId ?? semester.LecturerId.Value;
        if (studentRoster?.CourseClassId is null)
            ModelState.AddModelError(nameof(model.SemesterId), "Bạn chưa được xếp lớp học phần của môn này.");
        else if (await db.Topics.AnyAsync(x => x.CourseClassId == studentRoster.CourseClassId && x.Title.ToLower() == model.Title.ToLower(), ct))
            ModelState.AddModelError(nameof(model.Title), "Lớp học phần này đã có đề tài trùng tên.");
        if (!ModelState.IsValid)
        {
            var available = await GetProposalSemestersAsync(ct);
            await PopulateProposalSemestersAsync(available, model.SemesterId);
            ViewData["Nav"] = "topics"; ViewData["Title"] = "Đăng ký đề tài"; ViewData["Section"] = "Đề tài";
            return View(model);
        }

        var storedFile = proposalFile is null ? null : await StoreProposalAsync(proposalFile, ct);
        var topic = new Topic { Id = Guid.NewGuid(), Title = model.Title, Description = model.Description,
            ProposalStoredFileName = storedFile,
            ProposalOriginalFileName = proposalFile is null ? null : Path.GetFileName(proposalFile.FileName)[..Math.Min(Path.GetFileName(proposalFile.FileName).Length, 180)],
            LecturerId = targetLecturerId, ProposedByStudentId = studentId, SemesterId = semester.Id,
            CourseClassId = studentRoster!.CourseClassId, MaxTeams = 1, MaxMembersPerTeam = 3, Status = TopicStatus.Draft };
        var now = DateTimeOffset.UtcNow;
        db.Topics.Add(topic);
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = targetLecturerId, SemesterId = semester.Id,
            Title = "Đề tài sinh viên đề xuất cần xem xét", Body = $"Sinh viên gửi đề xuất: {topic.Title}.",
            Link = "/Lecturer/Topics", CreatedAt = now
        });
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = studentId, Action = "Gửi đề xuất đề tài đồ án",
            EntityType = "Topic", EntityId = topic.Id.ToString(), Details = $"Đợt={semester.Name}; tên đề tài={topic.Title}",
            RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", CreatedAt = now
        });
        try { await db.SaveChangesAsync(ct); }
        catch { if (storedFile is not null) DeleteProposal(storedFile); throw; }
        TempData["Status"] = "Đã gửi đăng ký đề tài cho giảng viên xem xét.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> DownloadProposal(Guid id, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var topic = await db.Topics.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id
            && item.ProposedByStudentId == studentId && item.ProposalStoredFileName != null, ct);
        if (topic?.ProposalStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-proposals", Path.GetFileName(topic.ProposalStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            topic.ProposalOriginalFileName ?? "De-xuat-de-tai.docx");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register([FromForm] Guid id, CancellationToken cancellationToken)
    {
        var result = await registration.RegisterAsync(id, User.GetUserId(), cancellationToken);
        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
            return Json(new { ok = result.Succeeded, message = result.Message, current = result.CurrentTeams, max = result.MaxTeams });
        TempData[result.Succeeded ? "Status" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Capacities([FromQuery] Guid[] ids, CancellationToken ct)
    {
        if (ids == null || ids.Length == 0) return Json(Array.Empty<object>());
        var data = await db.Topics.AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .Select(t => new
            {
                id = t.Id,
                current = t.Teams.Count,
                max = 2,
                remaining = Math.Max(0, 2 - t.Teams.Count)
            })
            .ToListAsync(ct);
        return Json(data);
    }

    private async Task<List<Semester>> GetProposalSemestersAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = await db.Semesters.AsNoTracking().Where(item => item.IsActive && !item.IsArchived
                && item.Kind == SemesterKind.Capstone && item.LecturerId != null
                && now >= item.RegistrationOpensAt && now <= item.RegistrationClosesAt)
            .OrderByDescending(item => item.RegistrationClosesAt).ToListAsync(ct);
        var eligible = new List<Semester>();
        foreach (var semester in candidates)
            if (await eligibility.IsEligibleAsync(User.GetUserId(), semester, ct)) eligible.Add(semester);
        return eligible;
    }

    private Task PopulateProposalSemestersAsync(IReadOnlyList<Semester> semesters, Guid? selectedId)
    {
        ViewBag.Semesters = new SelectList(semesters.Select(item => new
        {
            item.Id,
            Label = $"{(string.IsNullOrWhiteSpace(item.Major) ? "" : item.Major + " · ")}Khóa {item.CohortName} · {item.AcademicYear} {item.Name} · {item.CourseName}"
        }), "Id", "Label", selectedId);
        return Task.CompletedTask;
    }

    private static bool IsAllowedProposal(IFormFile file) => file.Length is > 0 and <= 10 * 1024 * 1024
        && Path.GetExtension(file.FileName).ToLowerInvariant() is ".doc" or ".docx";

    private async Task<string> StoreProposalAsync(IFormFile file, CancellationToken ct)
    {
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "topic-proposals");
        Directory.CreateDirectory(folder);
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var stored = $"{Guid.NewGuid():N}{extension}";
        await using var stream = System.IO.File.Create(Path.Combine(folder, stored));
        await file.CopyToAsync(stream, ct);
        return stored;
    }

    private void DeleteProposal(string stored)
    {
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-proposals", Path.GetFileName(stored));
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    public async Task<IActionResult> DownloadReference(Guid id, CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var topic = await db.Topics.AsNoTracking().Include(x => x.Semester)
            .FirstOrDefaultAsync(x => x.Id == id && x.ReferenceStoredFileName != null, ct);
        if (topic?.ReferenceStoredFileName is null || topic.Semester.IsArchived) return NotFound();
        var isMember = await db.Teams.AnyAsync(team => team.TopicId == id
            && team.Members.Any(member => member.StudentId == studentId), ct);
        var isOpenToStudents = topic.Status == TopicStatus.Open && topic.Semester.IsActive
            && !topic.Semester.IsArchived && topic.Semester.Kind == SemesterKind.Capstone;
        if (!isMember && !isOpenToStudents) return NotFound();
        if (!isMember && !await eligibility.IsEligibleAsync(studentId, topic.Semester, ct)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references", Path.GetFileName(topic.ReferenceStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", $"Tai-lieu-{topic.Id}{Path.GetExtension(path)}");
    }
}
