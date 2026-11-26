using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager")]
public sealed class AuditController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Nhật ký hệ thống"; ViewData["Section"] = "Nhật ký hệ thống";
        var rows = await db.AuditLogs.OrderByDescending(x => x.CreatedAt).Take(500).ToListAsync(ct);
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        ViewBag.Users = users; return View(rows);
    }
}
