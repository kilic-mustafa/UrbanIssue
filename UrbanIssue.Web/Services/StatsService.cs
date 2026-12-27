using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>One bar of a "by category" chart. Names are already in the current language.</summary>
public record CategoryCount(string Name, int Count);

/// <summary>A recent incident of the institution dashboard.</summary>
public record RecentIncident(int Id, string Description, string? CoverPhotoPath, string CategoryIcon, string CategoryTone, IncidentStatus Status, DateTime CreatedAt);

/// <summary>Numbers of the institution dashboard (PROJECT_PLAN 8.4, task E2/E4).</summary>
public class InstitutionDashboardStats
{
    /// <summary>All five statuses, in order, also those with zero incidents.</summary>
    public IReadOnlyDictionary<IncidentStatus, int> ByStatus { get; init; } = new Dictionary<IncidentStatus, int>();

    /// <summary>Average days from the report to the solution; null when nothing was solved yet.</summary>
    public double? AverageSolveDays { get; init; }
    public double? AverageRating { get; init; }
    public int RatingCount { get; init; }
    public int[] Stars { get; init; } = new int[5];
    public int[] Completed { get; init; } = new int[30];

    /// <summary>How many of the reports counted in <see cref="Last30Days"/> are solved by now.</summary>
    public int Last30Solved { get; init; }

    /// <summary>Incidents that came in during the last 30 days.</summary>
    public int Last30Days { get; init; }

    /// <summary>One value per day for the last 30 days, oldest first (<see cref="TrendDays"/> are the matching local dates).</summary>
    public IReadOnlyList<int> Trend { get; init; } = [];
    public IReadOnlyList<DateOnly> TrendDays { get; init; } = [];
    public IReadOnlyList<CategoryCount> ByCategory { get; init; } = [];
    public IReadOnlyList<RecentIncident> Recent { get; init; } = [];

    public int Total => ByStatus.Values.Sum();
}

/// <summary>One bar of the "by institution" chart. The unassigned incidents are one more bar with no name (the view names it).</summary>
public record InstitutionCount(string Name, int Count, bool IsUnassigned);

/// <summary>Numbers of the admin dashboard (PROJECT_PLAN 7.3, task E4).</summary>
public class AdminDashboardStats
{
    public int TotalCitizens { get; init; }
    public int ActiveInstitutions { get; init; }
    public int InstitutionUsers { get; init; }
    public int TotalIncidents { get; init; }
    public int SolvedIncidents { get; init; }

    /// <summary>Incidents waiting in the admin queue (no institution).</summary>
    public int Unassigned { get; init; }

    /// <summary>All five statuses, in order, also those with zero incidents.</summary>
    public IReadOnlyDictionary<IncidentStatus, int> ByStatus { get; init; } = new Dictionary<IncidentStatus, int>();

    /// <summary>The institutions by number of incidents, then the unassigned bar last.</summary>
    public IReadOnlyList<InstitutionCount> ByInstitution { get; init; } = [];
    public IReadOnlyList<CategoryCount> ByCategory { get; init; } = [];

    /// <summary>"City / District", the busiest first.</summary>
    public IReadOnlyList<CategoryCount> ByDistrict { get; init; } = [];
    public int Last30Days { get; init; }
    public IReadOnlyList<int> Trend { get; init; } = [];
    public IReadOnlyList<DateOnly> TrendDays { get; init; } = [];
}

/// <summary>
/// Statistics queries for the institution and admin dashboards (PROJECT_PLAN 4.3).
/// The institution numbers only count incidents assigned to that institution (PROJECT_PLAN 6.7).
/// </summary>
public class StatsService(AppDbContext db, TimeProvider time)
{
    public const int TrendDayCount = 30;
    public const int MaxDistrictBars = 15;

    public async Task<InstitutionDashboardStats> GetInstitutionDashboardStatsAsync(int institutionId, CancellationToken ct = default)
    {
        var mine = db.Incidents.AsNoTracking().Where(i => i.InstitutionId == institutionId);
        var english = CultureHelper.IsEnglish;

        var counts = await mine.GroupBy(i => i.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var byStatus = Enum.GetValues<IncidentStatus>().ToDictionary(s => s, s => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0);

        var solved = await mine.Where(i => i.Status == IncidentStatus.Solved && i.SolvedAt != null)
            .Select(i => new { i.CreatedAt, SolvedAt = i.SolvedAt!.Value }).ToListAsync(ct);
        double? averageSolve = solved.Count == 0 ? null : solved.Average(i => (i.SolvedAt - i.CreatedAt).TotalDays);

        var ratings = await mine.Where(i => i.Rating != null).Select(i => i.Rating!.Value).ToListAsync(ct);

        var (days, trend) = await TrendAsync(mine, ct);

        var sinceDay = time.GetUtcNow().UtcDateTime.AddDays(-(TrendDayCount + 1));
        var newlySolved = await mine.Where(i => i.CreatedAt >= sinceDay && i.Status == IncidentStatus.Solved)
            .Select(i => i.CreatedAt).ToListAsync(ct);

        var byCategory = await mine.GroupBy(i => new { i.Category.NameTr, i.Category.NameEn })
            .Select(g => new { g.Key.NameTr, g.Key.NameEn, Count = g.Count() })
            .ToListAsync(ct);

        var recent = await mine.OrderByDescending(i => i.CreatedAt).Take(5)
            .Select(i => new RecentIncident(
                i.Id, i.Description,
                i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault(),
                i.Category.Icon, i.Category.ColorKey, i.Status, i.CreatedAt))
            .ToListAsync(ct);

        return new InstitutionDashboardStats
        {
            ByStatus = byStatus,
            AverageSolveDays = averageSolve,
            AverageRating = ratings.Count == 0 ? null : ratings.Average(),
            RatingCount = ratings.Count,
            Stars = Enumerable.Range(1, 5).Select(n => ratings.Count(r => r == n)).ToArray(),
            Completed = days.Select(d => solved.Count(i => DateOnly.FromDateTime(DateTimeHelper.ToLocal(i.SolvedAt)) == d)).ToArray(),
            Last30Days = trend.Sum(),
            Last30Solved = newlySolved.Count(c => DateOnly.FromDateTime(DateTimeHelper.ToLocal(c)) >= days[0]),
            Trend = trend,
            TrendDays = days,
            ByCategory = byCategory.OrderByDescending(c => c.Count).ThenBy(c => c.NameTr)
                .Select(c => new CategoryCount(english ? c.NameEn : c.NameTr, c.Count)).ToList(),
            Recent = recent
        };
    }

    /// <summary>Numbers of the admin dashboard (PROJECT_PLAN 7.3, E4). Counts every incident, assigned or not.</summary>
    public async Task<AdminDashboardStats> GetAdminDashboardStatsAsync(CancellationToken ct = default)
    {
        var all = db.Incidents.AsNoTracking();
        var english = CultureHelper.IsEnglish;

        var citizens = await (from userRole in db.UserRoles
                              join role in db.Roles on userRole.RoleId equals role.Id
                              where role.Name == AppRoles.Citizen
                              select userRole.UserId).CountAsync(ct);
        var institutionUsers = await db.Users.CountAsync(u => u.InstitutionId != null, ct);
        var activeInstitutions = await db.Institutions.CountAsync(i => i.IsActive, ct);

        var statusCounts = await all.GroupBy(i => i.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var byStatus = Enum.GetValues<IncidentStatus>().ToDictionary(s => s, s => statusCounts.FirstOrDefault(c => c.Status == s)?.Count ?? 0);
        var unassigned = await all.CountAsync(i => i.InstitutionId == null, ct);

        // Every active institution is listed (also with zero), an inactive one only while it still has incidents
        var perInstitution = await db.Institutions.AsNoTracking()
            .Select(i => new { i.Name, i.IsActive, Count = db.Incidents.Count(x => x.InstitutionId == i.Id) })
            .Where(i => i.IsActive || i.Count > 0)
            .ToListAsync(ct);
        var byInstitution = perInstitution.OrderByDescending(i => i.Count).ThenBy(i => i.Name, StringComparer.CurrentCulture)
            .Select(i => new InstitutionCount(i.Name, i.Count, false)).ToList();
        byInstitution.Add(new InstitutionCount(string.Empty, unassigned, true));

        var byCategory = await all.GroupBy(i => new { i.Category.NameTr, i.Category.NameEn })
            .Select(g => new { g.Key.NameTr, g.Key.NameEn, Count = g.Count() })
            .ToListAsync(ct);
        var byDistrict = await all.GroupBy(i => new { City = i.City.Name, District = i.District.Name })
            .Select(g => new { g.Key.City, g.Key.District, Count = g.Count() })
            .ToListAsync(ct);

        var (days, trend) = await TrendAsync(all, ct);

        return new AdminDashboardStats
        {
            TotalCitizens = citizens,
            ActiveInstitutions = activeInstitutions,
            InstitutionUsers = institutionUsers,
            TotalIncidents = byStatus.Values.Sum(),
            SolvedIncidents = byStatus[IncidentStatus.Solved],
            Unassigned = unassigned,
            ByStatus = byStatus,
            ByInstitution = byInstitution,
            ByCategory = byCategory.OrderByDescending(c => c.Count).ThenBy(c => c.NameTr)
                .Select(c => new CategoryCount(english ? c.NameEn : c.NameTr, c.Count)).ToList(),
            ByDistrict = byDistrict.OrderByDescending(d => d.Count).ThenBy(d => d.City).ThenBy(d => d.District)
                .Take(MaxDistrictBars).Select(d => new CategoryCount($"{d.City} / {d.District}", d.Count)).ToList(),
            Trend = trend,
            TrendDays = days,
            Last30Days = trend.Sum()
        };
    }

    /// <summary>One bucket per local day for the last <see cref="TrendDayCount"/> days, so "today" is the Istanbul day and not the UTC day.</summary>
    private async Task<(List<DateOnly> Days, List<int> Counts)> TrendAsync(IQueryable<Incident> incidents, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTimeHelper.ToLocal(time.GetUtcNow().UtcDateTime));
        var days = Enumerable.Range(0, TrendDayCount).Select(offset => today.AddDays(offset - (TrendDayCount - 1))).ToList();
        var since = time.GetUtcNow().UtcDateTime.AddDays(-(TrendDayCount + 1));
        var created = await incidents.Where(i => i.CreatedAt >= since).Select(i => i.CreatedAt).ToListAsync(ct);
        var perDay = created.GroupBy(c => DateOnly.FromDateTime(DateTimeHelper.ToLocal(c))).ToDictionary(g => g.Key, g => g.Count());
        return (days, days.Select(d => perDay.GetValueOrDefault(d)).ToList());
    }
}
