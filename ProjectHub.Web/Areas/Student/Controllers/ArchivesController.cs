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
public sealed class ArchivesController(AppDbContext db, UserManager<AppUser> users) : Controller
{
    public async Task<IActionResult> Index(Guid? semesterId, string? search, CancellationToken ct)
    {
        ViewData["Nav"] = "student-archives";
        ViewData["Title"] = "Kho đồ án tham khảo";
        ViewData["Section"] = "Kho đồ án tham khảo";
        var term = string.IsNullOrWhiteSpace(search) ? string.Empty : search.Trim();
        if (term.Length > 100) term = term[..100];

        var student = await users.FindByIdAsync(User.GetUserId().ToString());
        if (student is null || string.IsNullOrWhiteSpace(student.Department))
        {
            ViewBag.Semesters = new SelectList(Array.Empty<SelectListItem>());
            ViewBag.Search = term;
            ViewBag.ResultLimitReached = false;
            ViewBag.ScopeUnavailable = true;
            return View(Array.Empty<ArchivedProjectSearchItem>());
        }

        var semesters = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone && item.IsArchived
                && item.Department == student.Department
                && (string.IsNullOrWhiteSpace(student.Major) || string.IsNullOrWhiteSpace(item.Major) || item.Major == student.Major))
            .OrderByDescending(item => item.AcademicYear).ThenBy(item => item.Name)
            .Select(item => new { item.Id, Label = item.AcademicYear + " · " + item.CohortName + " · " + item.CourseName + " · " + item.Name })
            .ToListAsync(ct);
        var selectedId = semesterId.HasValue && semesters.Any(item => item.Id == semesterId.Value)
            ? semesterId
            : null;
        ViewBag.Semesters = new SelectList(semesters, "Id", "Label", selectedId);
        ViewBag.SelectedSemesterId = selectedId;
        ViewBag.Search = term;
        ViewBag.ScopeUnavailable = false;

        var query = db.Teams.AsNoTracking().AsSplitQuery()
            .Include(team => team.Topic)
            .Include(team => team.Semester)
            .Where(team => team.TopicId != null && team.Semester.Kind == SemesterKind.Capstone && team.Semester.IsArchived
                && team.Topic!.IsArchivePublic
                && team.Semester.Department == student.Department
                && (string.IsNullOrWhiteSpace(student.Major) || string.IsNullOrWhiteSpace(team.Semester.Major) || team.Semester.Major == student.Major)
                && (!selectedId.HasValue || team.SemesterId == selectedId.Value));
        if (term.Length > 0)
        {
            query = query.Where(team => team.Topic!.Title.Contains(term)
                || team.Topic.Field.Contains(term)
                || team.Topic.Technologies.Contains(term)
                || team.Topic.Description.Contains(term)
                || team.Semester.AcademicYear.Contains(term));
        }

        var teams = await query.OrderByDescending(team => team.Semester.AcademicYear)
            .ThenBy(team => team.Topic!.Title)
            .Take(201)
            .ToListAsync(ct);
        var projects = teams.Select(team => new ArchivedProjectSearchItem(
                team.Semester.CohortName + " · " + team.Semester.Name,
                team.Semester.AcademicYear,
                team.Topic!.Title,
                team.Topic.Field,
                string.IsNullOrWhiteSpace(team.Topic.Description) ? team.Topic.Objectives : team.Topic.Description))
            .ToList();
        ViewBag.ResultLimitReached = projects.Count > 200;
        return View(projects.Take(200).ToList());
    }

}
