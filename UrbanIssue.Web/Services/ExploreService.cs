using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public enum ExploreTab { Open, Solved }

public enum ExploreSort { New, Top }

/// <summary>What the visitor chose on the Explore page (PROJECT_PLAN 6.5).</summary>
public record ExploreFilter(ExploreTab Tab, int? DistrictId, int? CategoryId, ExploreSort Sort);

/// <summary>One card of the feed; the texts are still the raw columns (the controller picks the language).</summary>
public record ExploreCard(int Id, string NameTr, string NameEn, string Icon, string Tone, string Description, string District, string City,
    string? Cover, int PhotoCount, IncidentStatus Status, DateTime CreatedAt, int SupportCount, bool IsSupported);

/// <summary>One pin of the map.</summary>
public record ExplorePin(int Id, double Latitude, double Longitude, IncidentStatus Status, string NameTr, string NameEn, string Icon, string Description);

/// <summary>
/// Queries of the Explore pages. Only public incidents are ever returned (6.4). "Active" = open incidents, "Solved" = solved ones, most recently
/// solved first; rejected incidents are in neither tab (they are only reachable by their link).
/// </summary>
public class ExploreService(AppDbContext db)
{
    /// <summary>12 divides every grid layout (1, 2, 3 and 4 columns), so the last row of a page is always full (6.5).</summary>
    public const int PageSize = 12;
    public const int MaxTake = 240;
    public const int MaxPins = 500;

    /// <summary>How many similar incidents the public detail page shows.</summary>
    public const int SimilarCount = 4;

    private static readonly IncidentStatus[] Open = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    /// <summary>The number of cards to show: a multiple of the page size between one page and <see cref="MaxTake"/>.</summary>
    public static int NormalizeTake(int take)
    {
        var pages = (int)Math.Ceiling(Math.Clamp(take, 1, MaxTake) / (double)PageSize);
        return pages * PageSize;
    }

    private IQueryable<Models.Incident> Filtered(ExploreFilter filter)
    {
        var query = db.Incidents.AsNoTracking().Where(i => i.IsPublic);
        query = filter.Tab == ExploreTab.Solved ? query.Where(i => i.Status == IncidentStatus.Solved) : query.Where(i => Open.Contains(i.Status));
        if (filter.DistrictId is int district) query = query.Where(i => i.DistrictId == district);
        if (filter.CategoryId is int category) query = query.Where(i => i.CategoryId == category);
        return query;
    }

    /// <summary>The first <paramref name="take"/> cards of the feed and the total number of matches.</summary>
    public async Task<(List<ExploreCard> Cards, int Total)> GetFeedAsync(ExploreFilter filter, int take, string? viewerId, CancellationToken ct = default)
    {
        var query = Filtered(filter);
        var total = await query.CountAsync(ct);

        IOrderedQueryable<Models.Incident> ordered;
        if (filter.Tab == ExploreTab.Solved) ordered = query.OrderByDescending(i => i.SolvedAt).ThenByDescending(i => i.Id);
        else if (filter.Sort == ExploreSort.Top) ordered = query.OrderByDescending(i => i.Supports.Count).ThenByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id);
        else ordered = query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id);

        var cards = await ToCards(ordered.Take(NormalizeTake(take)), viewerId).ToListAsync(ct);
        return (cards, total);
    }

    /// <summary>The most recently solved public incidents (landing page).</summary>
    public Task<List<ExploreCard>> GetRecentSolvedAsync(int count, string? viewerId, CancellationToken ct = default)
    {
        var query = db.Incidents.AsNoTracking().Where(i => i.IsPublic && i.Status == IncidentStatus.Solved)
            .OrderByDescending(i => i.SolvedAt).ThenByDescending(i => i.Id).Take(count);
        return ToCards(query, viewerId).ToListAsync(ct);
    }

    /// <summary>
    /// Similar incidents for the public detail page: public ones of the same category (not rejected, not the incident itself), the nearest first
    /// (ties: newest first), at most <paramref name="count"/>. The distance is ranked in the database with a flat approximation, which is exact
    /// enough to order incidents of one region.
    /// </summary>
    public async Task<List<ExploreCard>> GetSimilarAsync(int incidentId, string? viewerId, int count = 4, CancellationToken ct = default)
    {
        var origin = await db.Incidents.AsNoTracking().Where(i => i.Id == incidentId && i.IsPublic)
            .Select(i => new { i.CategoryId, i.Latitude, i.Longitude }).FirstOrDefaultAsync(ct);
        if (origin is null) return [];

        var lat = origin.Latitude;
        var lng = origin.Longitude;
        var scale = Math.Cos(lat * Math.PI / 180); // a degree of longitude is shorter than a degree of latitude
        var query = db.Incidents.AsNoTracking()
            .Where(i => i.IsPublic && i.CategoryId == origin.CategoryId && i.Id != incidentId && i.Status != IncidentStatus.Rejected)
            .OrderBy(i => (i.Latitude - lat) * (i.Latitude - lat) + (i.Longitude - lng) * scale * (i.Longitude - lng) * scale)
            .ThenByDescending(i => i.Id)
            .Take(count);
        return await ToCards(query, viewerId).ToListAsync(ct);
    }

    /// <summary>Pins for the map (newest first, at most <see cref="MaxPins"/>).</summary>
    public async Task<(List<ExplorePin> Pins, int Total)> GetPinsAsync(ExploreFilter filter, CancellationToken ct = default)
    {
        var query = Filtered(filter);
        var total = await query.CountAsync(ct);
        var pins = await query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).Take(MaxPins)
            .Select(i => new ExplorePin(i.Id, i.Latitude, i.Longitude, i.Status, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, i.Description))
            .ToListAsync(ct);
        return (pins, total);
    }

    private static IQueryable<ExploreCard> ToCards(IQueryable<Models.Incident> query, string? viewerId) =>
        query.Select(i => new ExploreCard(
            i.Id, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, i.Category.ColorKey, i.Description, i.District.Name, i.City.Name,
            i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault(),
            i.Photos.Count(p => p.Type == PhotoType.Before), i.Status, i.CreatedAt,
            i.Supports.Count, viewerId != null && i.Supports.Any(s => s.UserId == viewerId)));
}
