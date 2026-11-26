using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class GradeAppealsController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly UserManager<AppUser> users;

    public GradeAppealsController(AppDbContext db, UserManager<AppUser> users) : base(users)
    {
        this.db = db;
        this.users = users;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Phúc khảo";
        ViewData["Section"] = "Phúc khảo";
        ViewData["Nav"] = "appeals";
        var department = await DepartmentScopeAsync();
        var handlers = new Dictionary<Guid, AppUser>();
        foreach (var role in new[] { "Admin", "TrainingManager", "DepartmentHead" })
            foreach (var user in await users.GetUsersInRoleAsync(role))
            {
                var isInstitutionManager = await users.IsInRoleAsync(user, "Admin") || await users.IsInRoleAsync(user, "TrainingManager");
                if (user.IsActive && (department is null || isInstitutionManager || user.Department == department))
                    handlers[user.Id] = user;
            }
        ViewBag.Handlers = new SelectList(handlers.Values.OrderBy(user => user.FullName), "Id", "FullName");
        ViewBag.DefaultResponseDueAt = DateTimeOffset.Now.AddDays(3).ToString("yyyy-MM-ddTHH:mm");

        var appeals = await db.GradeAppeals
            .Include(item => item.Evaluation).ThenInclude(item => item!.Rubric)
            .Include(item => item.AssignedTo)
            .Include(item => item.Events).ThenInclude(item => item.Actor)
            .Where(item => department == null || db.Teams.Any(team => team.Id == item.TeamId && team.Semester.Department == department))
            .OrderBy(item => item.Status == GradeAppealStatuses.Pending ? 0 : 1)
            .ThenBy(item => item.ResponseDueAt)
            .ThenByDescending(item => item.SubmittedAt)
            .ToListAsync(ct);
        ViewBag.StudentNames = await db.Users.Where(user => appeals.Select(item => item.StudentId).Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.FullName, ct);
        return View(appeals);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(AssignGradeAppealViewModel model, CancellationToken ct)
    {
        var appeal = await db.GradeAppeals.Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == model.Id, ct);
        if (appeal is null || !await CanAccessTeamAsync(db, appeal.TeamId, ct)) return NotFound();
        if (appeal.Status != GradeAppealStatuses.Pending)
        {
            TempData["Error"] = "Chỉ phân công được phúc khảo đang chờ xử lý.";
            return RedirectToAction(nameof(Index));
        }
        if (model.AssignedToId == Guid.Empty || model.ResponseDueAt <= DateTimeOffset.UtcNow)
        {
            TempData["Error"] = "Chọn người xử lý và hạn phản hồi trong tương lai.";
            return RedirectToAction(nameof(Index));
        }

        var handler = await users.FindByIdAsync(model.AssignedToId.ToString());
        var isAllowedHandler = handler is not null && handler.IsActive
            && (await users.IsInRoleAsync(handler, "Admin") || await users.IsInRoleAsync(handler, "TrainingManager")
                || await users.IsInRoleAsync(handler, "DepartmentHead"));
        if (!isAllowedHandler || handler is null)
        {
            TempData["Error"] = "Người xử lý phải là tài khoản quản lý đang hoạt động.";
            return RedirectToAction(nameof(Index));
        }
        if (await users.IsInRoleAsync(handler, "DepartmentHead")
            && !await users.IsInRoleAsync(handler, "Admin") && !await users.IsInRoleAsync(handler, "TrainingManager"))
        {
            var semesterDepartment = await db.Teams.Where(team => team.Id == appeal.TeamId)
                .Select(team => team.Semester.Department).FirstAsync(ct);
            if (string.IsNullOrWhiteSpace(semesterDepartment)
                || !string.Equals(handler.Department?.Trim(), semesterDepartment.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Trưởng bộ môn chỉ xử lý phúc khảo trong khoa của mình.";
                return RedirectToAction(nameof(Index));
            }
        }

        var now = DateTimeOffset.UtcNow;
        appeal.AssignedToId = handler.Id;
        appeal.ResponseDueAt = model.ResponseDueAt;
        appeal.Events.Add(NewEvent(appeal.Id, User.GetUserId(), "Phân công xử lý", appeal.Status, appeal.Status,
            $"Phụ trách: {handler.FullName}; hạn phản hồi: {model.ResponseDueAt.ToLocalTime():dd/MM/yyyy HH:mm}", now));
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = handler.Id,
            Title = "Bạn được phân công xử lý phúc khảo", Body = "Hãy xem yêu cầu và phản hồi trước hạn.",
            Link = $"/Admin/GradeAppeals#{appeal.Id}", CreatedAt = now
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Phúc khảo vừa được cập nhật. Hãy tải lại danh sách.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã phân công người xử lý và lưu hạn phản hồi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(ReviewGradeAppealViewModel model, CancellationToken ct)
    {
        if (model.Status is not (GradeAppealStatuses.Accepted or GradeAppealStatuses.Rejected)
            || !ModelState.IsValid)
        {
            TempData["Error"] = "Chọn kết quả và ghi rõ cách xử lý phúc khảo.";
            return RedirectToAction(nameof(Index));
        }

        var appeal = await db.GradeAppeals.Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == model.Id, ct);
        if (appeal is null || !await CanAccessTeamAsync(db, appeal.TeamId, ct)) return NotFound();
        if (appeal.Status != GradeAppealStatuses.Pending)
        {
            TempData["Error"] = "Phúc khảo này đã có kết quả.";
            return RedirectToAction(nameof(Index));
        }
        var actorId = User.GetUserId();
        if (appeal.AssignedToId is Guid assigneeId && assigneeId != actorId
            && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();

        var now = DateTimeOffset.UtcNow;
        var previous = appeal.Status;
        appeal.Status = model.Status;
        appeal.ReviewNote = model.Note.Trim();
        appeal.ReviewedById = actorId;
        appeal.ReviewedAt = now;
        appeal.Events.Add(NewEvent(appeal.Id, actorId,
            model.Status == GradeAppealStatuses.Accepted ? "Chấp nhận phúc khảo" : "Từ chối phúc khảo",
            previous, appeal.Status, appeal.ReviewNote, now));
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = appeal.StudentId,
            Title = "Phúc khảo đã có kết quả", Body = appeal.ReviewNote,
            Link = $"/Student/GradeAppeals#{appeal.Id}", CreatedAt = now
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Phúc khảo vừa được người khác xử lý. Hãy tải lại danh sách.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Status"] = "Đã lưu kết quả phúc khảo.";
        return RedirectToAction(nameof(Index));
    }

    private static GradeAppealEvent NewEvent(Guid appealId, Guid actorId, string action,
        string? fromStatus, string toStatus, string note, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), GradeAppealId = appealId, ActorId = actorId,
        Action = action, FromStatus = fromStatus, ToStatus = toStatus,
        Note = note, CreatedAt = now
    };
}
