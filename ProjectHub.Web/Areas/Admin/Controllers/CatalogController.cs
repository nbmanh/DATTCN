using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager")]
public sealed class CatalogController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(AcademicCatalogKind? kind, string? search, CancellationToken ct)
    {
        ViewData["Nav"] = "catalog";
        ViewData["Title"] = "Danh mục dùng chung";
        ViewData["Section"] = "Danh mục dùng chung";
        IQueryable<AcademicCatalogEntry> query = db.AcademicCatalogEntries.AsNoTracking().Include(item => item.Parent);
        if (kind.HasValue && Enum.IsDefined(kind.Value)) query = query.Where(item => item.Kind == kind.Value);
        var term = string.IsNullOrWhiteSpace(search) ? string.Empty : search.Trim();
        if (term.Length > 100) term = term[..100];
        if (term.Length > 0) query = query.Where(item => item.Name.Contains(term));
        ViewBag.Kind = kind;
        ViewBag.Search = term;
        ViewBag.ParentOptions = await db.AcademicCatalogEntries.AsNoTracking().Where(item => item.IsActive)
            .OrderBy(item => item.Kind).ThenBy(item => item.Name).ToListAsync(ct);
        return View(await query.OrderBy(item => item.Kind).ThenBy(item => item.Name).Take(500).ToListAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AcademicCatalogKind kind, string? name, string? code, Guid? parentId, CancellationToken ct)
    {
        var value = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
        var codeValue = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        if (!Enum.IsDefined(kind) || value.Length is < 2 or > 150 || value.Any(char.IsControl)
            || (codeValue?.Length > 40) || (codeValue?.Any(char.IsControl) ?? false))
        {
            TempData["Error"] = "Nhập tên từ 2 đến 150 ký tự và mã không quá 40 ký tự.";
            return RedirectToAction(nameof(Index));
        }
        var expectedParentKind = kind switch
        {
            AcademicCatalogKind.Major => AcademicCatalogKind.Department,
            AcademicCatalogKind.Cohort => AcademicCatalogKind.Major,
            AcademicCatalogKind.AdministrativeClass => AcademicCatalogKind.Cohort,
            _ => (AcademicCatalogKind?)null
        };
        AcademicCatalogEntry? parent = null;
        if (expectedParentKind.HasValue)
        {
            if (!parentId.HasValue)
            {
                TempData["Error"] = "Danh mục này cần chọn cấp cha trước.";
                return RedirectToAction(nameof(Index));
            }
            parent = await db.AcademicCatalogEntries.FirstOrDefaultAsync(item => item.Id == parentId && item.IsActive, ct);
            if (parent is null || parent.Kind != expectedParentKind.Value)
            {
                TempData["Error"] = "Cấp cha không hợp lệ với loại danh mục đã chọn.";
                return RedirectToAction(nameof(Index));
            }
        }
        else if (parentId.HasValue)
        {
            TempData["Error"] = "Loại danh mục này không dùng cấp cha.";
            return RedirectToAction(nameof(Index));
        }

        var existing = await db.AcademicCatalogEntries.FirstOrDefaultAsync(item => item.Kind == kind && item.ParentId == parentId && item.Name == value, ct);
        if (codeValue is not null && await db.AcademicCatalogEntries.AnyAsync(item => item.Kind == kind && item.ParentId == parentId
            && item.Code == codeValue && (existing == null || item.Id != existing.Id), ct))
        {
            TempData["Error"] = "Mã đã được dùng trong cùng danh mục cha.";
            return RedirectToAction(nameof(Index));
        }
        if (existing is not null)
        {
            existing.IsActive = true;
            existing.Code = codeValue ?? existing.Code;
            TempData["Status"] = "Danh mục đã có sẵn và được mở lại.";
        }
        else
        {
            db.AcademicCatalogEntries.Add(new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(), Kind = kind, Name = value, Code = codeValue,
                ParentId = parentId, IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            });
            TempData["Status"] = "Đã thêm vào danh mục dùng chung.";
        }
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id, CancellationToken ct)
    {
        var item = await db.AcademicCatalogEntries.FirstOrDefaultAsync(entry => entry.Id == id, ct);
        if (item is null) return NotFound();
        if (item.IsActive && await db.AcademicCatalogEntries.AnyAsync(child => child.ParentId == id && child.IsActive, ct))
        {
            TempData["Error"] = "Hãy ngừng dùng các danh mục cấp dưới trước.";
            return RedirectToAction(nameof(Index));
        }
        item.IsActive = !item.IsActive;
        await db.SaveChangesAsync(ct);
        TempData["Status"] = item.IsActive ? "Đã bật lại danh mục." : "Đã ngừng dùng danh mục này.";
        return RedirectToAction(nameof(Index));
    }
}
