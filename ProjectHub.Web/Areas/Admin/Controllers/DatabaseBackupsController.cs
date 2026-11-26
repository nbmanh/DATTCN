using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public sealed class DatabaseBackupsController(
    DatabaseBackupService backups,
    AppDbContext db,
    ILogger<DatabaseBackupsController> logger) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Nav"] = "backups";
        ViewData["Title"] = "Sao lưu dữ liệu";
        ViewData["Section"] = "Sao lưu dữ liệu";
        try { return View(await backups.GetPageAsync(ct)); }
        catch (Exception ex) when (ex is SqlException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Could not load database backup files.");
            TempData["Error"] = "Không đọc được thư mục sao lưu. Hãy kiểm tra cấu hình và quyền truy cập.";
            return View(new DatabaseBackupPageViewModel(
                db.Database.GetDbConnection().Database,
                null,
                false,
                Array.Empty<DatabaseBackupFileViewModel>()));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        try
        {
            var backup = await backups.CreateAsync(ct);
            db.AuditLogs.Add(CreateAudit("Tạo bản sao lưu cơ sở dữ liệu", backup.FileName));
            await db.SaveChangesAsync(ct);
            TempData["Status"] = $"Đã tạo và kiểm tra bản sao lưu {backup.FileName}.";
        }
        catch (Exception ex) when (ex is SqlException or IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            logger.LogWarning(ex, "Database backup failed.");
            TempData["Error"] = "Không tạo được bản sao lưu. Hãy kiểm tra quyền SQL Server và thư mục lưu.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(string fileName, CancellationToken ct)
    {
        try
        {
            await backups.VerifyAsync(fileName, ct);
            db.AuditLogs.Add(CreateAudit("Kiểm tra bản sao lưu cơ sở dữ liệu", fileName));
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Bản sao lưu hợp lệ và có thể đọc được.";
        }
        catch (Exception ex) when (ex is SqlException or IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            logger.LogWarning(ex, "Database backup verification failed.");
            TempData["Error"] = "Bản sao lưu không hợp lệ hoặc SQL Server không đọc được tệp.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(string fileName, string confirmation, CancellationToken ct)
    {
        var databaseName = db.Database.GetDbConnection().Database;
        if (!string.Equals(confirmation?.Trim(), databaseName, StringComparison.Ordinal))
        {
            TempData["Error"] = $"Nhập đúng tên cơ sở dữ liệu {databaseName} để xác nhận phục hồi.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var safetyBackup = await backups.RestoreAsync(fileName, ct);
            db.ChangeTracker.Clear();
            db.AuditLogs.Add(CreateAudit("Phục hồi cơ sở dữ liệu", $"Tệp={fileName}; bản sao trước khi phục hồi={safetyBackup.FileName}"));
            await db.SaveChangesAsync(ct);
            TempData["Status"] = $"Đã phục hồi cơ sở dữ liệu. Bản sao trước khi phục hồi: {safetyBackup.FileName}.";
        }
        catch (Exception ex) when (ex is SqlException or IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            logger.LogError(ex, "Database restore failed.");
            TempData["Error"] = "Không phục hồi được dữ liệu. Bản sao hiện tại được giữ lại; hãy kiểm tra quyền SQL Server và thử lại trong thời gian bảo trì.";
        }
        return RedirectToAction(nameof(Index));
    }

    private AuditLog CreateAudit(string action, string details) => new()
    {
        Id = Guid.NewGuid(),
        ActorId = User.GetUserId(),
        Action = action,
        EntityType = "Database",
        EntityId = db.Database.GetDbConnection().Database,
        Details = details,
        RemoteAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
        CreatedAt = DateTimeOffset.UtcNow
    };
}
