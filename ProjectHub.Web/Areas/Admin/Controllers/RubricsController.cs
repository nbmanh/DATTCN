using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin,TrainingManager,DepartmentHead")]
public sealed class RubricsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewData["Nav"] = "rubrics";
        ViewData["Title"] = "Phiếu chấm";
        ViewData["Section"] = "Phiếu chấm";
        return View(await db.Rubrics.AsNoTracking().Include(item => item.Criteria).OrderBy(item => item.Name).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Nav"] = "rubrics";
        ViewData["Title"] = "Tạo phiếu chấm";
        ViewData["Section"] = "Phiếu chấm";
        return View(new RubricFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RubricFormViewModel model)
    {
        ViewData["Nav"] = "rubrics";
        ViewData["Title"] = "Tạo phiếu chấm";
        ViewData["Section"] = "Phiếu chấm";
        model.Criteria ??= [];
        var weight = model.Criteria.Sum(item => item.WeightPercentage);
        if (model.Criteria.Count == 0)
            ModelState.AddModelError(string.Empty, "Phiếu chấm phải có ít nhất một tiêu chí.");
        if (model.Criteria.Count > 20)
            ModelState.AddModelError(string.Empty, "Phiếu chấm được phép có tối đa 20 tiêu chí.");
        if (!Enum.IsDefined(model.Purpose))
            ModelState.AddModelError(nameof(model.Purpose), "Hãy chọn đúng loại phiếu đánh giá.");
        if (weight != 100)
            ModelState.AddModelError(string.Empty, "Tổng trọng số các tiêu chí phải bằng 100%.");
        if (!ModelState.IsValid)
            return View(model);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var latestVersion = await db.Rubrics.Where(item => item.Purpose == model.Purpose)
            .Select(item => (int?)item.Version).MaxAsync() ?? 0;
        if (model.IsPublished)
            await db.Rubrics.Where(item => item.IsPublished && item.Purpose == model.Purpose).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsPublished, false));
        db.Rubrics.Add(new Rubric
        {
            Id = Guid.NewGuid(),
            Name = model.Name.Trim(),
            Version = latestVersion + 1,
            Purpose = model.Purpose,
            IsPublished = model.IsPublished,
            Criteria = model.Criteria.Select(item => new RubricCriterion
            {
                Id = Guid.NewGuid(),
                Name = item.Name.Trim(),
                Description = item.Description.Trim(),
                LevelDescriptions = item.LevelDescriptions.Trim(),
                WeightPercentage = item.WeightPercentage,
                MaxScore = item.MaxScore
            }).ToList()
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Status"] = "Đã lưu phiếu chấm.";
        return RedirectToAction(nameof(Index));
    }
}
