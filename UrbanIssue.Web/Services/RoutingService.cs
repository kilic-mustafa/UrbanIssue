using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>The institution a report is sent to and how it was found. <see cref="InstitutionId"/> is null when nobody is responsible.</summary>
public record RoutingResult(int? InstitutionId, string? InstitutionName, string? LogoPath, RoutingSource? Source);

/// <summary>
/// Finds the responsible institution for category + city + district + road type (PROJECT_PLAN 6.2).
/// Owner: Mustafa.
/// </summary>
public class RoutingService(AppDbContext db)
{
    public async Task<RoutingResult> ResolveAsync(int categoryId, int cityId, int? districtId, RoadClass? roadClass, CancellationToken ct = default)
    {
        // every rule that fits the report, the most specific first: road type + district, road type + city, district, city
        var rule = await db.RoutingRules.AsNoTracking()
            .Where(r => r.CategoryId == categoryId
                        && r.CityId == cityId
                        && (r.DistrictId == districtId || r.DistrictId == null)
                        && (r.RoadClass == null || r.RoadClass == roadClass) // unknown road type: only general rules fit
                        && r.Institution.IsActive)
            .OrderByDescending(r => r.RoadClass != null)
            .ThenByDescending(r => r.DistrictId != null)
            .Select(r => new RoutingResult(r.InstitutionId, r.Institution.Name, r.Institution.LogoPath, RoutingSource.Rule))
            .FirstOrDefaultAsync(ct);
        if (rule is not null) return rule;

        // no rule fits: the coordinator institution of the category (when it is active)
        var coordinator = await db.Categories.AsNoTracking()
            .Where(c => c.Id == categoryId && c.DefaultInstitution != null && c.DefaultInstitution.IsActive)
            .Select(c => new RoutingResult(c.DefaultInstitutionId, c.DefaultInstitution!.Name, c.DefaultInstitution.LogoPath, RoutingSource.CategoryDefault))
            .FirstOrDefaultAsync(ct);

        // nobody: the incident goes to the "unassigned" queue of the administrators
        return coordinator ?? new RoutingResult(null, null, null, null);
    }
}
