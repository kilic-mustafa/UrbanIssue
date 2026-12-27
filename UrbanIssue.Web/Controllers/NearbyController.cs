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
public class NearbyController(AppDbContext db) : Controller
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
        var rows = await Candidates(db.Incidents.AsNoTracking(), User.GetUserId() ?? string.Empty, lat, lng)
            .Select(i => new { i.Id, i.Latitude, i.Longitude, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, i.Category.ColorKey, i.District.Name, i.CitizenId })
            .ToListAsync(ct);
        var nearby = rows.Select(i => new
        {
            id = i.Id, title = CultureHelper.IsEnglish ? i.NameEn : i.NameTr, district = i.Name, icon = i.Icon, tone = i.ColorKey, mine = i.CitizenId == User.GetUserId(),
            distance = GeoHelper.DistanceMeters(lat, lng, i.Latitude, i.Longitude)
        }).Where(i => i.distance <= Radius).OrderBy(i => i.distance).ThenBy(i => i.id)
            .Select(i => new { i.id, i.title, i.district, i.icon, i.tone, i.mine, meters = (int)Math.Round(i.distance) });
        return Json(nearby);
    }
}
