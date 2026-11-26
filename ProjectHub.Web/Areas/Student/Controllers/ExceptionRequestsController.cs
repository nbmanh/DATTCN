using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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
public sealed class ExceptionRequestsController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        SetPage();
        var studentId = User.GetUserId();
        var requests = await db.ExceptionRequests.AsNoTracking()
            .Where(item => item.StudentId == studentId)
            .Include(item => item.Semester)
            .Include(item => item.Team)
            .Include(item => item.AssignedTo)
            .Include(item => item.Placement).ThenInclude(item => item!.Company)
            .Include(item => item.Events).ThenInclude(item => item.Actor)
            .OrderByDescending(item => item.SubmittedAt)
            .ToListAsync(cancellationToken);
        var items = requests.Select(item => new StudentExceptionRequestListItem(
            item.Id, ExceptionRequestLabels.Scope(item.Scope), ExceptionRequestLabels.Kind(item.Kind), ContextName(item),
            item.Semester.Name, item.DesiredChange, item.Reason, item.Status, item.SubmittedAt,
            item.AssignedTo?.FullName, item.ResponseDueAt, item.ReviewNote, Events(item.Events),
            item.Semester.IsActive && !item.Semester.IsArchived)).ToList();

        ViewBag.CanRequest = await HasAvailableContextAsync(studentId, cancellationToken);
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        SetPage();
        var studentId = User.GetUserId();
        if (!await HasAvailableContextAsync(studentId, cancellationToken))
        {
            TempData["Error"] = "Bạn chưa có hồ sơ đồ án hoặc thực tập đang hoạt động để gửi yêu cầu.";
            return RedirectToAction(nameof(Index));
        }
        await PopulateFormAsync(studentId, cancellationToken);
        return View(new CreateExceptionRequestViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateExceptionRequestViewModel model, CancellationToken cancellationToken)
    {
        SetPage();
        var studentId = User.GetUserId();
        var context = await ResolveContextAsync(studentId, model.ContextKey, cancellationToken);
        if (context is null)
            ModelState.AddModelError(nameof(model.ContextKey), "Chọn đợt đồ án hoặc thực tập bạn đang tham gia.");
        else if (!ExceptionRequestLabels.IsAllowed(context.Scope, model.Kind))
            ModelState.AddModelError(nameof(model.Kind), "Loại yêu cầu không phù hợp với hồ sơ đã chọn.");
        if (context is not null && await db.ExceptionRequests.AnyAsync(item => (item.Status == ExceptionRequestStatus.Pending || item.Status == ExceptionRequestStatus.NeedsSupplement)
            && (context.TeamId != null ? item.TeamId == context.TeamId : item.PlacementId == context.PlacementId), cancellationToken))
            ModelState.AddModelError(string.Empty, "Hồ sơ này đang có yêu cầu chờ xử lý.");

        if (!ModelState.IsValid || context is null)
        {
            await PopulateFormAsync(studentId, cancellationToken);
            return View(model);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await db.ExceptionRequests.AnyAsync(item => (item.Status == ExceptionRequestStatus.Pending || item.Status == ExceptionRequestStatus.NeedsSupplement)
            && (context.TeamId != null ? item.TeamId == context.TeamId : item.PlacementId == context.PlacementId), cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            TempData["Error"] = "Hồ sơ này đang có yêu cầu chờ xử lý.";
            return RedirectToAction(nameof(Index));
        }
        var now = DateTimeOffset.UtcNow;
        var request = new ExceptionRequest
        {
            Id = Guid.NewGuid(), Scope = context.Scope, Kind = model.Kind,
            SemesterId = context.SemesterId, TeamId = context.TeamId, PlacementId = context.PlacementId,
            StudentId = studentId, DesiredChange = model.DesiredChange.Trim(), Reason = model.Reason.Trim(),
            SubmittedAt = now, Status = ExceptionRequestStatus.Pending
        };
        request.Events.Add(new ExceptionRequestEvent
        {
            Id = Guid.NewGuid(), ActorId = studentId, Action = "Gửi yêu cầu",
            ToStatus = ExceptionRequestStatus.Pending, Note = request.Reason, CreatedAt = now
        });
        db.ExceptionRequests.Add(request);
        await NotifyManagersAsync(context.SemesterId, "Yêu cầu phát sinh mới", $"{ExceptionRequestLabels.Kind(model.Kind)} · {request.DesiredChange}", $"/Admin/ExceptionRequests#{request.Id}");
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = "Đã gửi yêu cầu đến bộ phận quản lý.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Supplement(Guid id, SupplementExceptionRequestViewModel model, CancellationToken cancellationToken)
    {
        var studentId = User.GetUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var request = await db.ExceptionRequests.Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id && item.StudentId == studentId, cancellationToken);
        if (request is null) return NotFound();
        if (!await db.Semesters.AnyAsync(item => item.Id == request.SemesterId && item.IsActive && !item.IsArchived, cancellationToken))
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; yêu cầu chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (request.Status != ExceptionRequestStatus.NeedsSupplement || !ModelState.IsValid)
        {
            TempData["Error"] = "Yêu cầu chưa ở trạng thái cần bổ sung hoặc thông tin chưa hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var now = DateTimeOffset.UtcNow;
        request.Status = ExceptionRequestStatus.Pending;
        request.SubmittedAt = now;
        request.ResponseDueAt = null;
        request.Events.Add(new ExceptionRequestEvent
        {
            Id = Guid.NewGuid(), ActorId = studentId, Action = "Bổ sung thông tin",
            FromStatus = ExceptionRequestStatus.NeedsSupplement, ToStatus = ExceptionRequestStatus.Pending,
            Note = model.Note.Trim(), CreatedAt = now
        });
        await NotifyManagersAsync(request.SemesterId, "Sinh viên đã bổ sung thông tin", model.Note.Trim(), $"/Admin/ExceptionRequests#{request.Id}");
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Yêu cầu vừa được cập nhật. Hãy tải lại danh sách.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã gửi thông tin bổ sung.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateFormAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var items = new List<SelectListItem>();
        var teams = await db.Teams.AsNoTracking()
            .Where(item => item.Semester.IsActive && !item.Semester.IsArchived && item.Members.Any(member => member.StudentId == studentId))
            .OrderByDescending(item => item.Semester.RegistrationClosesAt)
            .Select(item => new { item.Id, item.Name, Semester = item.Semester.Name, Topic = item.Topic == null ? null : item.Topic.Title })
            .ToListAsync(cancellationToken);
        items.AddRange(teams.Select(item => new SelectListItem(
            $"Đồ án · {item.Name} · {item.Semester}{(string.IsNullOrWhiteSpace(item.Topic) ? "" : $" · {item.Topic}")}", $"P|{item.Id}")));

        var placements = await db.InternshipPlacements.AsNoTracking()
            .Where(item => item.StudentId == studentId && item.Semester.IsActive && !item.Semester.IsArchived)
            .OrderByDescending(item => item.Semester.RegistrationClosesAt)
            .Select(item => new { item.Id, Company = item.Company.Name, Semester = item.Semester.Name })
            .ToListAsync(cancellationToken);
        items.AddRange(placements.Select(item => new SelectListItem($"Thực tập · {item.Company} · {item.Semester}", $"I|{item.Id}")));

        ViewBag.Contexts = items;
    }

    private async Task<RequestContext?> ResolveContextAsync(Guid studentId, string? key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var parts = key.Split('|', 2);
        if (parts.Length != 2 || !Guid.TryParse(parts[1], out var id)) return null;
        if (parts[0] == "P")
        {
            var team = await db.Teams.AsNoTracking().Where(item => item.Id == id && item.Semester.IsActive && !item.Semester.IsArchived
                && item.Members.Any(member => member.StudentId == studentId))
                .Select(item => new RequestContext(ExceptionRequestScope.Project, item.SemesterId, item.Id, null))
                .FirstOrDefaultAsync(cancellationToken);
            return team;
        }
        if (parts[0] == "I")
        {
            return await db.InternshipPlacements.AsNoTracking().Where(item => item.Id == id && item.StudentId == studentId
                && item.Semester.IsActive && !item.Semester.IsArchived)
                .Select(item => new RequestContext(ExceptionRequestScope.Internship, item.SemesterId, null, item.Id))
                .FirstOrDefaultAsync(cancellationToken);
        }
        return null;
    }

    private async Task<bool> HasAvailableContextAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.Teams.AnyAsync(item => item.Semester.IsActive && !item.Semester.IsArchived && item.Members.Any(member => member.StudentId == studentId), cancellationToken)
        || await db.InternshipPlacements.AnyAsync(item => item.StudentId == studentId && item.Semester.IsActive && !item.Semester.IsArchived, cancellationToken);

    private async Task NotifyManagersAsync(Guid semesterId, string title, string body, string link)
    {
        var department = await db.Semesters.Where(item => item.Id == semesterId).Select(item => item.Department).FirstAsync();
        var recipients = new Dictionary<Guid, AppUser>();
        foreach (var role in new[] { "Admin", "TrainingManager" })
            foreach (var user in await users.GetUsersInRoleAsync(role))
                if (user.IsActive) recipients[user.Id] = user;
        foreach (var user in await users.GetUsersInRoleAsync("DepartmentHead"))
            if (user.IsActive && !string.IsNullOrWhiteSpace(department) && user.Department == department) recipients[user.Id] = user;

        var now = DateTimeOffset.UtcNow;
        foreach (var user in recipients.Values)
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = user.Id, SemesterId = semesterId,
                Title = title, Body = body, Link = link, CreatedAt = now
            });
    }

    private static string ContextName(ExceptionRequest item) => item.Scope switch
    {
        ExceptionRequestScope.Project => item.Team?.Name ?? "Đồ án",
        ExceptionRequestScope.Internship => item.Placement?.Company.Name ?? "Thực tập",
        _ => "Hồ sơ"
    };

    private static IReadOnlyList<ExceptionRequestEventListItem> Events(IEnumerable<ExceptionRequestEvent> events) => events
        .OrderBy(item => item.CreatedAt)
        .Select(item => new ExceptionRequestEventListItem(item.Action, item.ToStatus, item.Note,
            item.CreatedAt, item.Actor?.FullName ?? "Hệ thống"))
        .ToList();

    private void SetPage()
    {
        ViewData["Nav"] = "exception-requests";
        ViewData["Title"] = "Yêu cầu phát sinh";
        ViewData["Section"] = "Yêu cầu phát sinh";
    }

    private sealed record RequestContext(ExceptionRequestScope Scope, Guid SemesterId, Guid? TeamId, Guid? PlacementId);
}
