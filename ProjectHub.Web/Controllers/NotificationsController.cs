using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;

namespace ProjectHub.Web.Controllers;

[Authorize]
public sealed class NotificationsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) { ViewData["Title"] = "Thông báo của tôi"; ViewData["Section"] = "Thông báo"; return View(await db.AppNotifications.Where(x => x.UserId == User.GetUserId()).OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync(ct)); }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) { var item = await db.AppNotifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == User.GetUserId(), ct); if (item is null) return NotFound(); item.ReadAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(ct); return Redirect(item.Link ?? "/Notifications"); }
}
