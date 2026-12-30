using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Controllers;

/// <summary>Open public reports around the given position, for visitors too. The position is not stored.</summary>
[AllowAnonymous]
public class NearbyController(AppDbContext db, IStringLocalizer<SharedResource> text) : Controller
{
    public const int Radius = 500;
    /// <summary>Computers without GPS are only this exact; a worse position says nothing about the surroundings.</summary>
    public const int MaxAccuracy = 500;
    public const string RateLimit = "nearby";
    public const int RequestsPerMinute = 30;
    public record Position(double? Latitude, double? Longitude, double? Accuracy);
    public static bool Valid(Position? p) => p is { Latitude: >= -90 and <= 90,
        Longitude: >= -180 and <= 180, Accuracy: >= 0 and <= MaxAccuracy };

    public static IQueryable<Incident> Candidates(IQueryable<Incident> incidents, string user, double lat, double lng)
    {
        // A small margin compensates for rounding in the bounding box. The final check uses the actual distance.
        var box = GeoHelper.BoundingBox(lat, lng, Radius + 5);
        // private reports are visible only to the person who wrote them
        return incidents.Where(i => (i.IsPublic || i.CitizenId == user) &&
            (i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress) &&
            i.Latitude >= box.MinLat && i.Latitude <= box.MaxLat &&
            i.Longitude >= box.MinLng && i.Longitude <= box.MaxLng);
    }

    [HttpPost, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), EnableRateLimiting(RateLimit)]
    public async Task<IActionResult> Check([FromBody] Position? position, CancellationToken ct)
    {
        if (!ModelState.IsValid || !Valid(position)) return BadRequest();
        var lat = position!.Latitude!.Value;
        var lng = position.Longitude!.Value;
        var user = User.GetUserId() ?? string.Empty;
        var rows = await Candidates(db.Incidents.AsNoTracking(), user, lat, lng)
            .Select(i => new
            {
                i.Id, i.Latitude, i.Longitude, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, i.Category.ColorKey,
                District = i.District.Name, City = i.City.Name, i.CitizenId, i.Description, i.Status, i.CreatedAt,
                Cover = i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault(),
                Supports = i.Supports.Count, Supported = i.Supports.Any(s => s.UserId == user)
            })
            .ToListAsync(ct);
        var nearby = rows.Select(i => new { Row = i, Distance = GeoHelper.DistanceMeters(lat, lng, i.Latitude, i.Longitude) })
            .Where(x => x.Distance <= Radius).OrderBy(x => x.Distance).ThenBy(x => x.Row.Id)
            .Select(x => new
            {
                id = x.Row.Id, title = CultureHelper.IsEnglish ? x.Row.NameEn : x.Row.NameTr, district = x.Row.District, city = x.Row.City,
                icon = x.Row.Icon, tone = x.Row.ColorKey, mine = x.Row.CitizenId == user, meters = (int)Math.Round(x.Distance),
                description = x.Row.Description.Length > 140 ? x.Row.Description[..140] + "…" : x.Row.Description,
                cover = x.Row.Cover == null ? null : Url.Content("~/" + x.Row.Cover),
                status = x.Row.Status.ToString(), statusIcon = StatusHelper.Icon(x.Row.Status), statusLabel = text[StatusHelper.ResourceKey(x.Row.Status)].Value,
                time = DateTimeHelper.Relative(x.Row.CreatedAt, text), supports = x.Row.Supports, supported = x.Row.Supported
            });
        return Json(nearby);
    }
}
