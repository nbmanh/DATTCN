using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager")]
public sealed class ContentController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(string tab = "blogs", CancellationToken ct = default)
    {
        ViewData["Nav"] = "content";
        ViewData["Title"] = "Quản lý nội dung (Blog & Banner & Liên hệ)";
        ViewData["Section"] = "Quản lý nội dung";
        ViewBag.ActiveTab = tab;

        var blogs = await db.BlogPosts.AsNoTracking().OrderBy(b => b.Order).ThenByDescending(b => b.PublishedAt).ToListAsync(ct);
        var banners = await db.BannerAds.AsNoTracking().OrderBy(b => b.Order).ThenByDescending(b => b.CreatedAt).ToListAsync(ct);
        var contact = await db.ContactSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new DepartmentContactSetting();

        ViewBag.Blogs = blogs;
        ViewBag.Banners = banners;
        ViewBag.ContactSetting = contact;

        return View();
    }

    #region BLOG POSTS
    [HttpGet]
    public IActionResult CreateBlog()
    {
        ViewData["Nav"] = "content";
        ViewData["Title"] = "Thêm bài viết Blog mới";
        ViewData["Section"] = "Quản lý nội dung";
        return View(new BlogPost { Title = "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBlog(BlogPost model, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(model.Title))
            ModelState.AddModelError(nameof(model.Title), "Vui lòng nhập tiêu đề bài viết.");

        if (!ModelState.IsValid)
        {
            ViewData["Nav"] = "content";
            ViewData["Title"] = "Thêm bài viết Blog mới";
            return View(model);
        }

        model.Id = Guid.NewGuid();
        model.PublishedAt = DateTimeOffset.UtcNow;
        model.CreatedAt = DateTimeOffset.UtcNow;
        db.BlogPosts.Add(model);
        await db.SaveChangesAsync(ct);

        TempData["Status"] = "Đã thêm bài viết Blog mới thành công!";
        return RedirectToAction(nameof(Index), new { tab = "blogs" });
    }

    [HttpGet]
    public async Task<IActionResult> EditBlog(Guid id, CancellationToken ct)
    {
        ViewData["Nav"] = "content";
        ViewData["Title"] = "Chỉnh sửa bài viết";
        ViewData["Section"] = "Quản lý nội dung";
        var blog = await db.BlogPosts.FindAsync([id], ct);
        if (blog is null) return NotFound();
        return View(blog);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBlog(BlogPost model, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(model.Title))
            ModelState.AddModelError(nameof(model.Title), "Vui lòng nhập tiêu đề bài viết.");

        if (!ModelState.IsValid)
        {
            ViewData["Nav"] = "content";
            ViewData["Title"] = "Chỉnh sửa bài viết";
            return View(model);
        }

        var blog = await db.BlogPosts.FindAsync([model.Id], ct);
        if (blog is null) return NotFound();

        blog.Title = model.Title;
        blog.Category = model.Category;
        blog.Summary = model.Summary;
        blog.Content = model.Content;
        blog.ReadTime = model.ReadTime;
        blog.Author = model.Author;
        blog.ThemeColor = model.ThemeColor;
        blog.Emoji = model.Emoji;
        blog.Order = model.Order;
        blog.IsPublished = model.IsPublished;

        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã cập nhật bài viết thành công!";
        return RedirectToAction(nameof(Index), new { tab = "blogs" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBlog(Guid id, CancellationToken ct)
    {
        var blog = await db.BlogPosts.FindAsync([id], ct);
        if (blog is not null)
        {
            db.BlogPosts.Remove(blog);
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Đã xóa bài viết.";
        }
        return RedirectToAction(nameof(Index), new { tab = "blogs" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBlogPublish(Guid id, CancellationToken ct)
    {
        var blog = await db.BlogPosts.FindAsync([id], ct);
        if (blog is not null)
        {
            blog.IsPublished = !blog.IsPublished;
            await db.SaveChangesAsync(ct);
            TempData["Status"] = blog.IsPublished ? "Đã công bố bài viết." : "Đã chuyển bài viết về bản nháp ẩn.";
        }
        return RedirectToAction(nameof(Index), new { tab = "blogs" });
    }
    #endregion

    #region BANNER ADS
    [HttpGet]
    public IActionResult CreateBanner()
    {
        ViewData["Nav"] = "content";
        ViewData["Title"] = "Thêm Banner sự kiện mới";
        ViewData["Section"] = "Quản lý nội dung";
        return View(new BannerAd { Title = "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBanner(BannerAd model, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(model.Title))
            ModelState.AddModelError(nameof(model.Title), "Vui lòng nhập tiêu đề banner.");

        if (!ModelState.IsValid)
        {
            ViewData["Nav"] = "content";
            ViewData["Title"] = "Thêm Banner sự kiện mới";
            return View(model);
        }

        model.Id = Guid.NewGuid();
        model.CreatedAt = DateTimeOffset.UtcNow;
        db.BannerAds.Add(model);
        await db.SaveChangesAsync(ct);

        TempData["Status"] = "Đã thêm Banner mới thành công!";
        return RedirectToAction(nameof(Index), new { tab = "banners" });
    }

    [HttpGet]
    public async Task<IActionResult> EditBanner(Guid id, CancellationToken ct)
    {
        ViewData["Nav"] = "content";
        ViewData["Title"] = "Chỉnh sửa Banner";
        ViewData["Section"] = "Quản lý nội dung";
        var banner = await db.BannerAds.FindAsync([id], ct);
        if (banner is null) return NotFound();
        return View(banner);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBanner(BannerAd model, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(model.Title))
            ModelState.AddModelError(nameof(model.Title), "Vui lòng nhập tiêu đề banner.");

        if (!ModelState.IsValid)
        {
            ViewData["Nav"] = "content";
            ViewData["Title"] = "Chỉnh sửa Banner";
            return View(model);
        }

        var banner = await db.BannerAds.FindAsync([model.Id], ct);
        if (banner is null) return NotFound();

        banner.Title = model.Title;
        banner.Subtitle = model.Subtitle;
        banner.Description = model.Description;
        banner.ActionText = model.ActionText;
        banner.ActionUrl = model.ActionUrl;
        banner.DetailsContent = model.DetailsContent;
        banner.ExtraInfo = model.ExtraInfo;
        banner.ThemeGradient = model.ThemeGradient;
        banner.GraphicIcon = model.GraphicIcon;
        banner.GraphicSub = model.GraphicSub;
        banner.Order = model.Order;
        banner.IsActive = model.IsActive;

        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã cập nhật Banner thành công!";
        return RedirectToAction(nameof(Index), new { tab = "banners" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBanner(Guid id, CancellationToken ct)
    {
        var banner = await db.BannerAds.FindAsync([id], ct);
        if (banner is not null)
        {
            db.BannerAds.Remove(banner);
            await db.SaveChangesAsync(ct);
            TempData["Status"] = "Đã xóa Banner.";
        }
        return RedirectToAction(nameof(Index), new { tab = "banners" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBannerActive(Guid id, CancellationToken ct)
    {
        var banner = await db.BannerAds.FindAsync([id], ct);
        if (banner is not null)
        {
            banner.IsActive = !banner.IsActive;
            await db.SaveChangesAsync(ct);
            TempData["Status"] = banner.IsActive ? "Đã bật hiển thị Banner." : "Đã tạm ẩn Banner.";
        }
        return RedirectToAction(nameof(Index), new { tab = "banners" });
    }
    #endregion

    #region CONTACT SETTINGS
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateContactSetting(DepartmentContactSetting model, CancellationToken ct)
    {
        var setting = await db.ContactSettings.FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            model.Id = Guid.NewGuid();
            model.UpdatedAt = DateTimeOffset.UtcNow;
            db.ContactSettings.Add(model);
        }
        else
        {
            setting.DepartmentName = model.DepartmentName ?? "";
            setting.DepartmentSubtitle = model.DepartmentSubtitle ?? "";
            setting.Address = model.Address ?? "";
            setting.OfficePhone = model.OfficePhone ?? "";
            setting.Hotline = model.Hotline ?? "";
            setting.Email = model.Email ?? "";
            setting.WorkingHours = model.WorkingHours ?? "";
            setting.ZaloGroupName = model.ZaloGroupName ?? "";
            setting.ZaloGroupNote = model.ZaloGroupNote ?? "";
            setting.FanpageName = model.FanpageName ?? "";
            setting.FanpageNote = model.FanpageNote ?? "";
            setting.AiAssistantNote = model.AiAssistantNote ?? "";
            setting.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        TempData["Status"] = "Đã lưu thông tin liên hệ và kênh hỗ trợ thành công!";
        return RedirectToAction(nameof(Index), new { tab = "contact" });
    }
    #endregion
}
