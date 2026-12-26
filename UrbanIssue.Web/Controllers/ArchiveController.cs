using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Controllers;

public record ArchivePage(List<Incident> Items, List<Category> Categories, string? Query, int? Year,
    int? CategoryId, IncidentStatus? Status, int Page, int Pages, string Panel);

[Authorize(Roles = AppRoles.SuperAdmin + "," + AppRoles.InstitutionUser)]
public class ArchiveController(AppDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, int? year, int? categoryId, IncidentStatus? status, int page = 1,
        CancellationToken ct = default)
    {
        if (!ModelState.IsValid || year is < 1900 or > 9998 || q?.Length > 100) return BadRequest();
        var admin = User.IsInRole(AppRoles.SuperAdmin);
        var query = db.Incidents.AsNoTracking();
        if (!admin)
        {
            if (User.GetInstitutionId() is not int id) return Forbid();
            query = query.Where(i => i.InstitutionId == id);
        }
        q = q?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            if (int.TryParse(q.TrimStart('#'), out var number)) query = query.Where(i => i.Id == number);
            else
            {
                var term = q.ToLowerInvariant();
                query = query.Where(i => i.Address.ToLower().Contains(term) || i.Description.ToLower().Contains(term));
            }
        }
        if (year.HasValue)
        {
            var from = new DateTime(year.Value, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-3);
            var until = from.AddYears(1);
            query = query.Where(i => i.CreatedAt >= from && i.CreatedAt < until);
        }
        if (categoryId != null) query = query.Where(i => i.CategoryId == categoryId);
        if (status != null) query = query.Where(i => i.Status == status);
        const int size = 20;
        var pages = Math.Max(1, (await query.CountAsync(ct) + size - 1) / size);
        page = Math.Clamp(page, 1, pages);
        var list = await query.Include(i => i.Category).OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return View(new ArchivePage(list, await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct),
            q, year, categoryId, status, page, pages, admin ? "Admin" : "Institution"));
    }
}
