using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public record CityBoard(List<Announcement> Notices, List<District> Districts, int? Following,
    List<Resolution> Results, int Count, double? Average, Satisfaction Happy);
public record Resolution(int Id, string Name, string? LogoPath, int Count, double Hours, double? Rating);
/// <summary>What citizens said about solved public reports: all ratings in numbers, and the comments their authors shared.</summary>
public record Satisfaction(int Ratings, double Average, int HappyPercent, List<Praise> Comments);
public record Praise(string Author, string? PhotoPath, string Comment, int Rating);

public class CityService(AppDbContext db, TimeProvider time)
{
    public Task<List<District>> Districts(CancellationToken ct) =>
        db.Districts.AsNoTracking().OrderBy(d => d.City.Name).ThenBy(d => d.Name).Include(d => d.City).ToListAsync(ct);

    public async Task<CityBoard> Board(string? user, int? institution, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var following = user == null ? null : await db.DistrictSubscriptions.Where(s => s.UserId == user)
            .Select(s => (int?)s.DistrictId).SingleOrDefaultAsync(ct);
        var notices = db.Announcements.AsNoTracking().Include(a => a.Institution).Include(a => a.District)
            .Where(a => a.Institution.IsActive && !a.Withdrawn && a.EndsAt > now);
        if (institution != null) notices = notices.Where(a => a.InstitutionId == institution);
        var list = await notices.OrderByDescending(a => following != null && a.DistrictId == following)
            .ThenByDescending(a => a.CreatedAt).ToListAsync(ct);
        var results = await ResolutionQuery(db, now, institution).ToListAsync(ct);
        var count = results.Sum(r => r.Count);
        return new(list, await Districts(ct), following, results.OrderBy(r => r.Hours).ToList(),
            count, count == 0 ? null : results.Sum(r => r.Hours * r.Count) / count, await Happiness(ct));
    }

    private async Task<Satisfaction> Happiness(CancellationToken ct)
    {
        var rated = db.Incidents.AsNoTracking().Where(i => i.IsPublic && i.Status == IncidentStatus.Solved && i.Rating != null);
        var total = await rated.CountAsync(ct);
        if (total == 0) return new(0, 0, 0, []);
        var average = await rated.AverageAsync(i => (double)i.Rating!, ct);
        var happy = await rated.CountAsync(i => i.Rating >= 4, ct);
        var comments = await rated.Where(i => i.FeedbackShared && i.FeedbackComment != null && i.Rating >= 4
                && i.Citizen.IsActive)
            .OrderByDescending(i => i.FeedbackAt).ThenByDescending(i => i.Id).Take(3)
            .Select(i => new { i.Citizen.FullName, i.Citizen.PhotoPath, i.FeedbackComment, i.Rating }).ToListAsync(ct);
        return new(total, average, Math.Min(99, (int)Math.Round(100.0 * happy / total)),
            comments.Select(c => new Praise(StatusHelper.ShortName(c.FullName), c.PhotoPath, c.FeedbackComment!, c.Rating!.Value)).ToList());
    }

    public static IQueryable<Resolution> ResolutionQuery(AppDbContext db, DateTime now, int? institution)
    {
        var since = now.AddDays(-90);
        var solved = db.Incidents.Where(i => i.Status == IncidentStatus.Solved && i.IsPublic &&
            i.SolvedAt >= since && i.SolvedAt <= now && i.SolvedAt >= i.CreatedAt && i.InstitutionId != null);
        if (institution != null) solved = solved.Where(i => i.InstitutionId == institution);
        // a transferred report counts from the day it reached this institution
        return solved.Select(i => new
            {
                i.InstitutionId, i.Institution!.Name, i.Institution.LogoPath, i.Rating, SolvedAt = i.SolvedAt!.Value,
                Received = i.History.Where(h => h.Type == HistoryType.Transferred && h.ToInstitutionId == i.InstitutionId)
                    .Max(h => (DateTime?)h.CreatedAt) ?? i.CreatedAt
            })
            .GroupBy(i => new { i.InstitutionId, i.Name, i.LogoPath })
            .Select(g => new Resolution(g.Key.InstitutionId!.Value, g.Key.Name, g.Key.LogoPath, g.Count(),
                g.Average(i => (i.SolvedAt - i.Received).TotalHours), g.Average(i => (double?)i.Rating)));
    }

    public async Task<bool> Follow(string user, int? district, CancellationToken ct)
    {
        var row = await db.DistrictSubscriptions.FindAsync([user], ct);
        if (district is int id)
        {
            if (!await db.Districts.AnyAsync(d => d.Id == id, ct)) return false;
            if (row == null) db.DistrictSubscriptions.Add(new() { UserId = user, DistrictId = id });
            else row.DistrictId = id;
        }
        else if (row != null) db.DistrictSubscriptions.Remove(row);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Publish(int institution, int? district, string? title, string? body, int hours, CancellationToken ct,
        string? titleEn = null, string? bodyEn = null)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 120 || string.IsNullOrWhiteSpace(body)
            || titleEn?.Length > 120 || bodyEn?.Length > 1200
            || string.IsNullOrWhiteSpace(titleEn) != string.IsNullOrWhiteSpace(bodyEn)
            || body.Length > 1200 || hours is < 1 or > 720
            || !await db.Institutions.AnyAsync(i => i.Id == institution && i.IsActive, ct)
            || (district != null && !await db.Districts.AnyAsync(d => d.Id == district, ct))) return false;

        var now = time.GetUtcNow().UtcDateTime;
        var notice = new Announcement { Title = title.Trim(), Body = body.Trim(),
            TitleEn = titleEn?.Trim(), BodyEn = bodyEn?.Trim(), DistrictId = district,
            InstitutionId = institution, CreatedAt = now, EndsAt = now.AddHours(hours) };
        db.Announcements.Add(notice);
        var recipients = await db.DistrictSubscriptions.Where(s => s.User.IsActive &&
            (district == null || s.DistrictId == district)).Select(s => s.UserId).ToListAsync(ct);
        foreach (var id in recipients)
            db.Notifications.Add(new() { UserId = id, Announcement = notice, Type = NotificationType.Announcement, CreatedAt = now });
        await db.SaveChangesAsync(ct);
        return true;
    }
}
