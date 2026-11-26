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

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class ExceptionRequestsController : DepartmentScopedAdminController
{
    private readonly AppDbContext db;
    private readonly UserManager<AppUser> users;

    public ExceptionRequestsController(AppDbContext db, UserManager<AppUser> users) : base(users)
    {
        this.db = db;
        this.users = users;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        SetPage();
        var department = await DepartmentScopeAsync();
        await PopulateHandlersAsync(department);
        ViewBag.DefaultResponseDueAt = DateTimeOffset.Now.AddDays(3).ToString("yyyy-MM-ddTHH:mm");
        var requests = await db.ExceptionRequests.AsNoTracking()
            .Where(item => department == null || item.Semester.Department == department)
            .Include(item => item.Semester).Include(item => item.Student).Include(item => item.Team)
            .Include(item => item.AssignedTo)
            .Include(item => item.Placement).ThenInclude(item => item!.Company)
            .Include(item => item.Events).ThenInclude(item => item.Actor)
            .OrderBy(item => item.Status == ExceptionRequestStatus.Pending ? 0
                : item.Status == ExceptionRequestStatus.NeedsSupplement ? 1
                : item.Status == ExceptionRequestStatus.Approved ? 2 : 3)
            .ThenByDescending(item => item.SubmittedAt)
            .ToListAsync(cancellationToken);
        var items = requests.Select(item => new AdminExceptionRequestListItem(
            item.Id, ExceptionRequestLabels.Scope(item.Scope), ExceptionRequestLabels.Kind(item.Kind), ContextName(item),
            item.Semester.Name, item.Student.FullName, item.DesiredChange, item.Reason, item.Status,
            item.SubmittedAt, item.AssignedToId, item.AssignedTo?.FullName, item.ResponseDueAt, item.ReviewNote,
            item.Events.OrderBy(entry => entry.CreatedAt).Select(entry => new ExceptionRequestEventListItem(
                entry.Action, entry.ToStatus, entry.Note, entry.CreatedAt, entry.Actor?.FullName ?? "Hệ thống")).ToList(),
            item.Semester.IsActive && !item.Semester.IsArchived))
            .ToList();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(Guid id, AssignExceptionRequestViewModel model, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var request = await db.ExceptionRequests.Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null || !await CanAccessSemesterAsync(db, request.SemesterId, cancellationToken)) return NotFound();
        if (!await IsSemesterWritableAsync(request.SemesterId, cancellationToken))
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; yêu cầu chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (request.Status != ExceptionRequestStatus.Pending)
        {
            TempData["Error"] = "Chỉ phân công được yêu cầu đang chờ xử lý.";
            return RedirectToAction(nameof(Index));
        }
        if (!ModelState.IsValid || model.AssignedToId == Guid.Empty || model.ResponseDueAt <= DateTimeOffset.UtcNow)
        {
            TempData["Error"] = "Chọn người xử lý và hạn phản hồi trong tương lai.";
            return RedirectToAction(nameof(Index));
        }

        var handler = await users.FindByIdAsync(model.AssignedToId.ToString());
        var isInstitutionManager = handler is not null
            && (await users.IsInRoleAsync(handler, "Admin") || await users.IsInRoleAsync(handler, "TrainingManager"));
        var isDepartmentHead = handler is not null && await users.IsInRoleAsync(handler, "DepartmentHead");
        if (handler is null || !handler.IsActive || (!isInstitutionManager && !isDepartmentHead))
        {
            TempData["Error"] = "Người xử lý phải là tài khoản quản lý đang hoạt động.";
            return RedirectToAction(nameof(Index));
        }
        if (isDepartmentHead && !isInstitutionManager)
        {
            var department = await db.Semesters.Where(item => item.Id == request.SemesterId)
                .Select(item => item.Department).FirstAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(department)
                || !string.Equals(handler.Department?.Trim(), department.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Trưởng bộ môn chỉ xử lý yêu cầu trong khoa của mình.";
                return RedirectToAction(nameof(Index));
            }
        }

        var now = DateTimeOffset.UtcNow;
        request.AssignedToId = handler.Id;
        request.ResponseDueAt = model.ResponseDueAt;
        request.Events.Add(new ExceptionRequestEvent
        {
            Id = Guid.NewGuid(), ActorId = User.GetUserId(), Action = "Phân công xử lý",
            FromStatus = request.Status, ToStatus = request.Status,
            Note = $"Phụ trách: {handler.FullName}; hạn phản hồi: {model.ResponseDueAt.ToLocalTime():dd/MM/yyyy HH:mm}",
            CreatedAt = now
        });
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = handler.Id, SemesterId = request.SemesterId,
            Title = "Bạn được phân công xử lý yêu cầu",
            Body = $"{ExceptionRequestLabels.Kind(request.Kind)} · vui lòng phản hồi trước {model.ResponseDueAt.ToLocalTime():dd/MM/yyyy HH:mm}.",
            Link = $"/Admin/ExceptionRequests#{request.Id}", CreatedAt = now
        });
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
        TempData["Status"] = "Đã phân công và lưu hạn phản hồi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, ReviewExceptionRequestViewModel model, CancellationToken cancellationToken)
    {
        if (model.Status is not (ExceptionRequestStatus.Approved or ExceptionRequestStatus.Rejected or ExceptionRequestStatus.NeedsSupplement)
            || (model.ResponseDueAt.HasValue && model.ResponseDueAt.Value <= DateTimeOffset.UtcNow))
        {
            TempData["Error"] = "Kiểm tra lại quyết định và hạn phản hồi.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var request = await db.ExceptionRequests.Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null || !await CanAccessSemesterAsync(db, request.SemesterId, cancellationToken)) return NotFound();
        if (!await IsSemesterWritableAsync(request.SemesterId, cancellationToken))
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; yêu cầu chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (request.Status != ExceptionRequestStatus.Pending)
        {
            TempData["Error"] = "Yêu cầu này đã được xử lý.";
            return RedirectToAction(nameof(Index));
        }
        if (request.AssignedToId is null)
        {
            TempData["Error"] = "Hãy phân công người xử lý và hạn phản hồi trước khi ra quyết định.";
            return RedirectToAction(nameof(Index));
        }
        if (request.AssignedToId is Guid assignedToId && assignedToId != User.GetUserId()
            && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Ghi rõ quyết định để người gửi biết cách xử lý tiếp.";
            return RedirectToAction(nameof(Index));
        }

        var previousStatus = request.Status;
        request.Status = model.Status;
        request.ReviewedById = User.GetUserId();
        request.ReviewedAt = DateTimeOffset.UtcNow;
        request.ResponseDueAt = model.ResponseDueAt ?? request.ResponseDueAt;
        request.ReviewNote = model.ReviewNote.Trim();
        request.Events.Add(new ExceptionRequestEvent
        {
            Id = Guid.NewGuid(), ActorId = request.ReviewedById,
            Action = model.Status switch
            {
                ExceptionRequestStatus.Approved => "Duyệt yêu cầu",
                ExceptionRequestStatus.NeedsSupplement => "Yêu cầu bổ sung thông tin",
                _ => "Từ chối yêu cầu"
            },
            FromStatus = previousStatus, ToStatus = model.Status, Note = request.ReviewNote,
            CreatedAt = request.ReviewedAt.Value
        });
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = request.StudentId, SemesterId = request.SemesterId,
            Title = model.Status switch
            {
                ExceptionRequestStatus.Approved => "Yêu cầu đã được duyệt",
                ExceptionRequestStatus.NeedsSupplement => "Yêu cầu cần bổ sung thông tin",
                _ => "Yêu cầu chưa được duyệt"
            },
            Body = request.ReviewNote, Link = $"/Student/ExceptionRequests#{request.Id}", CreatedAt = request.ReviewedAt.Value
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Yêu cầu vừa được người khác cập nhật. Hãy tải lại danh sách.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Status"] = model.Status switch
        {
            ExceptionRequestStatus.Approved => "Đã đồng ý yêu cầu. Cập nhật hồ sơ theo nội dung đã ghi rồi xác nhận hoàn tất.",
            ExceptionRequestStatus.NeedsSupplement => "Đã yêu cầu sinh viên bổ sung thông tin.",
            _ => "Đã từ chối và lưu lý do phản hồi."
        };
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(Guid id, string? completionNote, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(completionNote) || completionNote.Trim().Length < 5 || completionNote.Trim().Length > 1200)
        {
            TempData["Error"] = "Ghi rõ thay đổi đã thực hiện trước khi hoàn tất yêu cầu.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var request = await db.ExceptionRequests.Include(item => item.Events)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null || !await CanAccessSemesterAsync(db, request.SemesterId, cancellationToken)) return NotFound();
        if (!await IsSemesterWritableAsync(request.SemesterId, cancellationToken))
        {
            TempData["Error"] = "Đợt không hoạt động hoặc đã lưu trữ; yêu cầu chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        if (request.Status != ExceptionRequestStatus.Approved)
        {
            TempData["Error"] = "Chỉ yêu cầu đã được đồng ý mới có thể hoàn tất.";
            return RedirectToAction(nameof(Index));
        }
        if (request.AssignedToId is Guid assignedToId && assignedToId != User.GetUserId()
            && !User.IsInRole("Admin") && !User.IsInRole("TrainingManager")) return Forbid();

        var now = DateTimeOffset.UtcNow;
        request.Status = ExceptionRequestStatus.Completed;
        request.ReviewedById = User.GetUserId();
        request.ReviewedAt = now;
        request.ReviewNote = completionNote.Trim();
        request.Events.Add(new ExceptionRequestEvent
        {
            Id = Guid.NewGuid(), ActorId = request.ReviewedById,
            Action = "Xác nhận đã cập nhật hồ sơ", FromStatus = ExceptionRequestStatus.Approved,
            ToStatus = ExceptionRequestStatus.Completed, Note = request.ReviewNote, CreatedAt = now
        });
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = request.StudentId, SemesterId = request.SemesterId,
            Title = "Yêu cầu đã được xử lý", Body = request.ReviewNote,
            Link = $"/Student/ExceptionRequests#{request.Id}", CreatedAt = now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Yêu cầu vừa được người khác cập nhật. Hãy tải lại danh sách.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Status"] = "Đã ghi nhận việc cập nhật hồ sơ và đóng yêu cầu.";
        return RedirectToAction(nameof(Index));
    }

    private static string ContextName(ExceptionRequest item) => item.Scope switch
    {
        ExceptionRequestScope.Project => item.Team?.Name ?? "Đồ án",
        ExceptionRequestScope.Internship => item.Placement?.Company.Name ?? "Thực tập",
        _ => "Hồ sơ"
    };

    private Task<bool> IsSemesterWritableAsync(Guid semesterId, CancellationToken cancellationToken) =>
        db.Semesters.IgnoreQueryFilters().AnyAsync(item => item.Id == semesterId
            && !item.IsDeleted && item.IsActive && !item.IsArchived, cancellationToken);

    private void SetPage()
    {
        ViewData["Nav"] = "exception-requests";
        ViewData["Title"] = "Yêu cầu phát sinh";
        ViewData["Section"] = "Yêu cầu phát sinh";
    }

    private async Task PopulateHandlersAsync(string? department)
    {
        var handlers = new Dictionary<Guid, AppUser>();
        foreach (var role in new[] { "Admin", "TrainingManager", "DepartmentHead" })
            foreach (var user in await users.GetUsersInRoleAsync(role))
            {
                var isInstitutionManager = await users.IsInRoleAsync(user, "Admin")
                    || await users.IsInRoleAsync(user, "TrainingManager");
                if (user.IsActive && (department is null || isInstitutionManager
                    || string.Equals(user.Department?.Trim(), department, StringComparison.OrdinalIgnoreCase)))
                    handlers[user.Id] = user;
            }
        ViewBag.Handlers = new SelectList(handlers.Values.OrderBy(user => user.FullName), "Id", "FullName");
    }
}
