using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

/// <summary>Small JSON endpoints used by forms and filters.</summary>
public class LookupController(AppDbContext db, RoutingService routing, IncidentReportService reports, IStringLocalizer<SharedResource> localizer) : Controller
{
    private static readonly StringComparer TurkishOrder = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: false);

    /// <summary>Districts of a city, sorted in Turkish alphabetical order. Public: the Explore filter needs it too.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Districts(int cityId, CancellationToken ct)
    {
        var districts = await db.Districts.AsNoTracking()
            .Where(d => d.CityId == cityId)
            .Select(d => new { id = d.Id, name = d.Name })
            .ToListAsync(ct);
        return Json(districts.OrderBy(d => d.name, TurkishOrder));
    }

    /// <summary>
    /// Road class of the road that reverse geocoding found (PROJECT_PLAN 6.9). The mapping lives in <see cref="RoadClassHelper"/> only;
    /// the wizard sends the OSM values here and keeps the answer in a hidden field. Null = unknown.
    /// </summary>
    [HttpGet, Authorize(Roles = AppRoles.Citizen), ActionName("RoadClass")]
    public IActionResult ResolveRoadClass(string? highway, [FromQuery(Name = "ref")] string? reference)
        => Json(new { roadClass = RoadClassHelper.FromOsm(highway, reference)?.ToString() });

    /// <summary>The institution a report with these values would be sent to (the confirmation step of the wizard shows it).</summary>
    [HttpGet, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> ResolveInstitution(int categoryId, int cityId, int? districtId, string? roadClass, CancellationToken ct)
    {
        if (!RoadClassHelper.TryParse(roadClass, out var road)) return BadRequest();
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId && c.IsActive, ct)) return BadRequest();
        if (!await db.Cities.AnyAsync(c => c.Id == cityId, ct)) return BadRequest();
        if (districtId is int district && !await db.Districts.AnyAsync(d => d.Id == district && d.CityId == cityId, ct)) return BadRequest();

        var result = await routing.ResolveAsync(categoryId, cityId, districtId, road, ct);
        return Json(new
        {
            institution = result.InstitutionId is null ? null : new
            {
                id = result.InstitutionId,
                name = result.InstitutionName,
                initials = StatusHelper.Initials(result.InstitutionName ?? string.Empty),
                logoUrl = string.IsNullOrEmpty(result.LogoPath) ? null : Url.Content("~/" + result.LogoPath)
            },
            source = result.Source?.ToString() // "Rule", "CategoryDefault" or null (nobody: unassigned queue)
        });
    }

    /// <summary>
    /// Open public incidents of the same category within 150 m (PROJECT_PLAN 6.5.1): the wizard asks before a duplicate is reported.
    /// The citizen's own incidents are left out. At most three, nearest first.
    /// </summary>
    [HttpGet, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> NearbyIncidents(double lat, double lng, int categoryId, CancellationToken ct)
    {
        return Card(await reports.FindNearbyAsync(lat, lng, categoryId, User.GetUserId()!, ct));
    }

    /// <summary>The same question with the written description, which the AI compares (POST: the text must not end up in addresses).</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen), EnableRateLimiting(AssistantController.RateLimit)]
    public async Task<IActionResult> Duplicates([FromQuery] double lat, [FromQuery] double lng, [FromQuery] int categoryId, [FromForm] string? description,
        [FromServices] DuplicateFinder finder, CancellationToken ct)
        => Card(await finder.FindAsync(lat, lng, categoryId, User.GetUserId()!, description, ct));

    private JsonResult Card(List<NearbyIncident> nearby)
    {
        return Json(nearby.Select(n => new
        {
            id = n.Id,
            description = n.Description.Length > 140 ? n.Description[..140].TrimEnd() + "…" : n.Description,
            address = n.Address,
            meters = n.Meters,
            status = n.Status.ToString(),
            statusLabel = localizer["Status_" + n.Status].Value,
            supportCount = n.SupportCount,
            supported = n.IsSupported,
            coverUrl = string.IsNullOrEmpty(n.CoverPhotoPath) ? null : Url.Content("~/" + n.CoverPhotoPath),
            detailUrl = Url.Action("Details", "Explore", new { id = n.Id })
        }));
    }
}
