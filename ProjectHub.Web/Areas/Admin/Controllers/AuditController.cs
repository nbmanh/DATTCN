using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager")]
public sealed class AuditController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(
        string? actionType,
        string? search,
        DateTime? fromDate,
        DateTime? toDate,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Nhật ký hệ thống";
        ViewData["Section"] = "Nhật ký hệ thống";

        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(actionType))
        {
            var act = actionType.Trim();
            query = query.Where(x => x.Action.Contains(act));
        }

        if (fromDate.HasValue)
        {
            var fromOffset = new DateTimeOffset(DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Local)).ToUniversalTime();
            query = query.Where(x => x.CreatedAt >= fromOffset);
        }

        if (toDate.HasValue)
        {
            var toOffset = new DateTimeOffset(DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Local)).ToUniversalTime();
            query = query.Where(x => x.CreatedAt < toOffset);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var matchedUserIds = await db.Users.AsNoTracking()
                .Where(u => u.FullName.Contains(term) || (u.UserName != null && u.UserName.Contains(term)))
                .Select(u => u.Id)
                .ToListAsync(ct);

            query = query.Where(x =>
                x.Action.Contains(term)
                || x.EntityId.Contains(term)
                || x.Details.Contains(term)
                || (x.ActorId != null && matchedUserIds.Contains(x.ActorId.Value)));
        }

        const int pageSize = 50;
        page = Math.Max(1, page);
        var totalCount = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var rows = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var actorIds = rows.Where(x => x.ActorId.HasValue).Select(x => x.ActorId!.Value).Distinct().ToList();
        var users = actorIds.Count > 0
            ? await db.Users.AsNoTracking().Where(x => actorIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.FullName, ct)
            : new Dictionary<Guid, string>();

        ViewBag.ActionTypes = await db.AuditLogs.AsNoTracking()
            .Select(x => x.Action)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);
        ViewBag.Users = users;
        ViewBag.ActionType = actionType;
        ViewBag.Search = search;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = totalCount;

        return View(rows);
    }
}
