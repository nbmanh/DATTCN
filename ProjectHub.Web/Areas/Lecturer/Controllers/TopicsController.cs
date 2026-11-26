using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class TopicsController(AppDbContext db, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(Guid? periodId, Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage("Đề tài của tôi");
        var lecturerId = User.GetUserId();
        var courses = await db.Semesters.AsNoTracking().Where(item => item.Kind == SemesterKind.Capstone && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId))
                && (!periodId.HasValue || item.AcademicPeriodId == periodId))
            .OrderBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(cancellationToken);
        ViewBag.CanCreate = await db.Semesters.AnyAsync(item => item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), cancellationToken);
        ViewBag.Courses = new SelectList(courses, "Id", "Label", semesterId);
        ViewBag.Periods = new SelectList(await db.AcademicPeriods.AsNoTracking().Where(period => period.IsActive
                && db.Semesters.Any(item => item.AcademicPeriodId == period.Id && item.Kind == SemesterKind.Capstone
                    && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId))))
            .OrderByDescending(period => period.AcademicYear).ThenBy(period => period.Name)
            .Select(period => new { period.Id, Label = period.Name + " · " + period.AcademicYear }).ToListAsync(cancellationToken), "Id", "Label", periodId);
        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.SelectedPeriodId = periodId;
        var items = await db.Topics.AsNoTracking()
            .Include(item => item.Semester)
            .Where(item => item.LecturerId == lecturerId && (!periodId.HasValue || item.Semester.AcademicPeriodId == periodId)
                && (!semesterId.HasValue || item.SemesterId == semesterId.Value))
            .OrderByDescending(item => item.Status == TopicStatus.Open)
            .ThenBy(item => item.Title)
            .Select(item => new TopicListItem(item.Id, item.Title, "", item.Semester.AcademicYear + " · " + item.Semester.Name + " · " + item.Semester.CourseName + " · " + item.Semester.CohortName, item.CurrentTeams, item.MaxTeams, item.Status, item.ReviewNote, item.ReferenceStoredFileName != null, Guid.Empty, item.ProposedByStudentId != null, false, null, item.Semester.IsActive && !item.Semester.IsArchived, item.ProposalStoredFileName != null))
            .ToListAsync();
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        SetPage("Đăng đề tài");
        await PopulateCoursesAsync(cancellationToken);
        await PopulateResearchFieldsAsync(cancellationToken);
        return View(new TopicFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Create(TopicFormViewModel model, IFormFile? referenceFile, CancellationToken cancellationToken)
    {
        SetPage("Đăng đề tài");
        var semester = model.SemesterId == Guid.Empty ? null : await db.Semesters.FirstOrDefaultAsync(
            item => item.Id == model.SemesterId && item.Kind == SemesterKind.Capstone && !item.IsArchived
                && (item.LecturerId == User.GetUserId() || item.Topics.Any(topic => topic.LecturerId == User.GetUserId())), cancellationToken);
        if (semester is null || !semester.IsActive)
            ModelState.AddModelError(nameof(model.SemesterId), "Hãy chọn một khóa/lớp môn đang được phân công và mở.");
        if (semester is not null && await db.Topics.AnyAsync(x => x.SemesterId == semester.Id && x.Title.ToLower() == model.Title.Trim().ToLower(), cancellationToken))
            ModelState.AddModelError(nameof(model.Title), "Đợt này đã có đề tài trùng tên. Hãy tra cứu kho đề tài hoặc đổi tên để tránh tạo bản ghi trùng.");
        if (referenceFile is not null && (!IsAllowedReference(referenceFile)
            || !await UploadedFileValidator.HasExpectedContentAsync(referenceFile, cancellationToken)))
            ModelState.AddModelError("ReferenceFile", "Tệp phải đúng định dạng PDF, Word hoặc ZIP và tối đa 10 MB.");
        if (!ModelState.IsValid)
        {
            await PopulateCoursesAsync(cancellationToken);
            await PopulateResearchFieldsAsync(cancellationToken);
            return View(model);
        }

        var storedReference = referenceFile is null ? null : await StoreReferenceAsync(referenceFile, cancellationToken);
        db.Topics.Add(new Topic
        {
            Id = Guid.NewGuid(),
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Objectives = model.Objectives.Trim(),
            KnowledgeRequirements = model.KnowledgeRequirements.Trim(),
            Technologies = model.Technologies.Trim(),
            Field = model.Field.Trim(),
            ReferenceStoredFileName = storedReference,
            LecturerId = User.GetUserId(),
            SemesterId = semester!.Id,
            MaxTeams = model.MaxTeams,
            CurrentTeams = 0,
            MaxMembersPerTeam = model.MaxMembersPerTeam,
            Status = TopicStatus.Draft
        });
        try { await db.SaveChangesAsync(cancellationToken); }
        catch { if (storedReference is not null) DeleteReference(storedReference); throw; }
        TempData["Status"] = "Đã gửi đề tài. Giáo vụ sẽ duyệt trước khi sinh viên đăng ký.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        SetPage("Sửa đề tài");
        var topic = await db.Topics.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();
        if (!await db.Semesters.AnyAsync(item => item.Id == topic.SemesterId && item.IsActive && !item.IsArchived, cancellationToken))
        {
            TempData["Error"] = "Đợt đã đóng; đề tài chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        await PopulateResearchFieldsAsync(cancellationToken);
        ViewBag.CourseLabel = await db.Semesters.Where(item => item.Id == topic.SemesterId)
            .Select(item => item.CohortName + " · " + item.CourseName + " · " + item.Name)
            .FirstOrDefaultAsync(cancellationToken);
        return View(new TopicFormViewModel
        {
            Id = topic.Id,
            SemesterId = topic.SemesterId,
            Title = topic.Title,
            Description = topic.Description,
            Objectives = topic.Objectives,
            KnowledgeRequirements = topic.KnowledgeRequirements,
            Technologies = topic.Technologies,
            Field = topic.Field,
            ReviewNote = topic.ReviewNote,
            HasReference = topic.ReferenceStoredFileName is not null,
            MaxTeams = topic.MaxTeams,
            MaxMembersPerTeam = topic.MaxMembersPerTeam
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Edit(Guid id, TopicFormViewModel model, IFormFile? referenceFile, CancellationToken cancellationToken)
    {
        SetPage("Sửa đề tài");
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();
        if (topic.Status is not (TopicStatus.Draft or TopicStatus.RevisionRequested))
        { TempData["Error"] = "Chỉ chỉnh sửa được đề tài đang chờ duyệt hoặc được yêu cầu sửa."; return RedirectToAction(nameof(Index)); }
        var semester = await db.Semesters.FirstAsync(item => item.Id == topic.SemesterId, cancellationToken);
        if (!semester.IsActive || semester.IsArchived)
        { TempData["Error"] = "Đợt đã đóng; đề tài chỉ được xem."; return RedirectToAction(nameof(Index)); }
        if (semester.LecturerId is null)
            semester.LecturerId = User.GetUserId();
        ViewBag.CourseLabel = await db.Semesters.Where(item => item.Id == topic.SemesterId)
            .Select(item => item.CohortName + " · " + item.CourseName + " · " + item.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (model.MaxTeams < topic.CurrentTeams)
            ModelState.AddModelError(nameof(model.MaxTeams), $"Đề tài hiện đã có {topic.CurrentTeams} nhóm.");
        if (await db.Topics.AnyAsync(x => x.SemesterId == topic.SemesterId && x.Id != topic.Id && x.Title.ToLower() == model.Title.Trim().ToLower(), cancellationToken))
            ModelState.AddModelError(nameof(model.Title), "Đợt này đã có đề tài trùng tên. Hãy tra cứu kho đề tài hoặc đổi tên để tránh tạo bản ghi trùng.");
        if (referenceFile is not null && (!IsAllowedReference(referenceFile)
            || !await UploadedFileValidator.HasExpectedContentAsync(referenceFile, cancellationToken)))
            ModelState.AddModelError("ReferenceFile", "Tệp phải đúng định dạng PDF, Word hoặc ZIP và tối đa 10 MB.");

        if (!ModelState.IsValid)
        {
            model.Id = id;
            await PopulateResearchFieldsAsync(cancellationToken);
            return View(model);
        }

        var oldReference = topic.ReferenceStoredFileName;
        var newReference = referenceFile is null ? oldReference : await StoreReferenceAsync(referenceFile, cancellationToken);
        topic.Title = model.Title.Trim();
        topic.Description = model.Description.Trim();
        topic.Objectives = model.Objectives.Trim(); topic.KnowledgeRequirements = model.KnowledgeRequirements.Trim(); topic.Technologies = model.Technologies.Trim(); topic.Field = model.Field.Trim();
        topic.MaxTeams = model.MaxTeams;
        topic.MaxMembersPerTeam = model.MaxMembersPerTeam;
        topic.ReferenceStoredFileName = newReference;
        if (topic.Status == TopicStatus.RevisionRequested) { topic.Status = TopicStatus.Draft; topic.ReviewNote = ""; }
        try { await db.SaveChangesAsync(cancellationToken); }
        catch { if (referenceFile is not null && newReference is not null) DeleteReference(newReference); throw; }
        if (referenceFile is not null && oldReference is not null) DeleteReference(oldReference);
        TempData["Status"] = "Đã cập nhật đề tài.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> DownloadReference(Guid id, CancellationToken ct)
    {
        var topic = await db.Topics.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.LecturerId == User.GetUserId(), ct);
        if (topic?.ReferenceStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references", Path.GetFileName(topic.ReferenceStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", $"Tai-lieu-{topic.Id}{Path.GetExtension(path)}");
    }

    public async Task<IActionResult> DownloadProposal(Guid id, CancellationToken ct)
    {
        var topic = await db.Topics.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id
            && item.LecturerId == User.GetUserId() && item.ProposalStoredFileName != null, ct);
        if (topic?.ProposalStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-proposals", Path.GetFileName(topic.ProposalStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", topic.ProposalOriginalFileName ?? "De-xuat-de-tai.docx");
    }

    private static bool IsAllowedReference(IFormFile file) => file.Length is > 0 and <= 10 * 1024 * 1024 && (Path.GetExtension(file.FileName).ToLowerInvariant() is ".pdf" or ".doc" or ".docx" or ".zip");

    private async Task<string> StoreReferenceAsync(IFormFile file, CancellationToken ct)
    {
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references");
        Directory.CreateDirectory(folder);
        var stored = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using var stream = System.IO.File.Create(Path.Combine(folder, stored));
        await file.CopyToAsync(stream, ct);
        return stored;
    }

    private void DeleteReference(string stored)
    {
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references", Path.GetFileName(stored));
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    private async Task PopulateCoursesAsync(CancellationToken cancellationToken)
    {
        var courses = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone && !item.IsArchived && (item.LecturerId == User.GetUserId() || item.Topics.Any(topic => topic.LecturerId == User.GetUserId())) && item.IsActive)
            .OrderBy(item => item.CohortName).ThenBy(item => item.CourseName)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.Name + " · " + item.CourseName + " · " + item.CohortName })
            .ToListAsync(cancellationToken);
        ViewBag.Courses = new SelectList(courses, "Id", "Label");
    }

    private async Task PopulateResearchFieldsAsync(CancellationToken ct)
    {
        ViewBag.ResearchFields = await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.ResearchField && item.IsActive)
            .OrderBy(item => item.Name).Select(item => item.Name).ToListAsync(ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == topic.SemesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived || topic.Status is not (TopicStatus.Draft or TopicStatus.RevisionRequested or TopicStatus.Rejected))
        {
            TempData["Error"] = "Chỉ xóa được đề tài chưa duyệt trong đợt đang mở.";
            return RedirectToAction(nameof(Index));
        }
        if (await db.Teams.AnyAsync(item => item.TopicId == id, cancellationToken)
            || await db.TopicPreferences.AnyAsync(item => item.TopicId == id, cancellationToken)
            || await db.MatchingAssignments.AnyAsync(item => item.TopicId == id, cancellationToken))
        {
            TempData["Error"] = "Không thể xóa đề tài đã có nhóm, nguyện vọng hoặc kết quả ghép.";
            return RedirectToAction(nameof(Index));
        }

        var storedReference = topic.ReferenceStoredFileName;
        db.Topics.Remove(topic);
        await db.SaveChangesAsync(cancellationToken);
        if (storedReference is not null) DeleteReference(storedReference);
        TempData["Status"] = "Đã xóa đề tài.";
        return RedirectToAction(nameof(Index));
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "topics";
        ViewData["Title"] = title;
        ViewData["Section"] = "Đề tài";
    }
}
