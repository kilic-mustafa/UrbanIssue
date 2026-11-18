using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Development-only tools. In every other environment the whole controller returns 404.
/// /Dev/Components shows the shared partials with the seeded sample data, so both developers can see how they look.
/// </summary>
[AllowAnonymous]
public class DevController(AppDbContext db, IWebHostEnvironment env, IStringLocalizer<SharedResource> localizer) : Controller
{
    public async Task<IActionResult> Components(CancellationToken ct)
    {
        if (!env.IsDevelopment()) return NotFound();

        var incidents = await db.Incidents.AsNoTracking()
            .Include(i => i.Category).Include(i => i.District).Include(i => i.City)
            .Include(i => i.Photos).Include(i => i.Supports)
            .Where(i => i.IsPublic)
            .OrderByDescending(i => i.Supports.Count).ThenByDescending(i => i.CreatedAt)
            .Take(4)
            .ToListAsync(ct);

        var model = new ComponentGalleryViewModel
        {
            Cards = incidents.Select(i => new IssueCardViewModel
            {
                Id = i.Id,
                Href = "#",
                CategoryName = StatusHelper.CategoryName(i.Category),
                CategoryIcon = i.Category.Icon,
                CategoryTone = i.Category.ColorKey,
                Description = i.Description,
                DistrictName = i.District.Name,
                CityName = i.City.Name,
                CoverPhotoPath = i.Photos.Where(p => p.Type == Models.Enums.PhotoType.Before).Select(p => p.FilePath).FirstOrDefault(),
                PhotoCount = i.Photos.Count(p => p.Type == Models.Enums.PhotoType.Before),
                Status = i.Status,
                CreatedAt = i.CreatedAt,
                SupportCount = i.Supports.Count
            }).ToList(),
            Logos = await db.Institutions.AsNoTracking().OrderBy(i => i.Id).Take(8)
                .Select(i => new InstitutionLogoViewModel(i.Name, i.LogoPath, 48, i.Id)).ToListAsync(ct)
        };

        var timelineSource = await db.Incidents
            .Include(i => i.History).ThenInclude(h => h.User).ThenInclude(u => u.Institution)
            .Include(i => i.History).ThenInclude(h => h.FromInstitution)
            .Include(i => i.History).ThenInclude(h => h.ToInstitution)
            .AsSplitQuery()
            // show a long timeline that includes an institution-to-institution transfer
            .Where(i => i.History.Count > 3 && i.History.Any(h => h.Type == Models.Enums.HistoryType.Transferred && h.FromInstitutionId != null))
            .OrderBy(i => i.Id)
            .FirstOrDefaultAsync(ct);
        if (timelineSource is not null) model.Timeline = TimelineBuilder.Build(timelineSource, localizer, showNotes: true);

        return View(model);
    }
}
