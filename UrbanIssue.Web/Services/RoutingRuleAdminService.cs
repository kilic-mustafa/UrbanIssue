using Microsoft.EntityFrameworkCore;
using Npgsql;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>One institution's area of responsibility: the same region (+ road type) for several categories.</summary>
public record RuleCreateRequest(int InstitutionId, int CityId, int? DistrictId, RoadClass? RoadClass, IReadOnlyCollection<int> CategoryIds);

public enum RuleCreateStatus
{
    Created,

    /// <summary>Unknown or inactive institution / category, unknown city, district of another city, no category, bad road type.</summary>
    Invalid,

    /// <summary>A rule for the same (category, city, district, road type) already exists. Nothing was created.</summary>
    Conflict
}

/// <summary>A rule that blocks a new one: the category and the institution that already owns that area.</summary>
public record RuleConflict(Category Category, string InstitutionName);

public record RuleCreateResult(RuleCreateStatus Status, int Count, IReadOnlyList<RuleConflict> Conflicts)
{
    public bool Succeeded => Status == RuleCreateStatus.Created;
}

/// <summary>
/// Admin side of routing rules (PROJECT_PLAN 6.2, 7.3). The "area of responsibility" form creates one rule per
/// selected category. Only one rule may exist per (category, city, district, road type): the check runs in code
/// before saving (so the message can name the owner) and the unique index in the database backs it up.
/// A request is all or nothing.
/// </summary>
public class RoutingRuleAdminService(AppDbContext db, TimeProvider time)
{
    public async Task<RuleCreateResult> CreateAsync(RuleCreateRequest request, CancellationToken ct = default)
    {
        var categoryIds = request.CategoryIds.Distinct().ToList();
        if (categoryIds.Count == 0) return Invalid();
        if (request.RoadClass is { } road && !Enum.IsDefined(road)) return Invalid();

        if (!await db.Institutions.AnyAsync(i => i.Id == request.InstitutionId && i.IsActive, ct)) return Invalid();
        if (!await db.Cities.AnyAsync(c => c.Id == request.CityId, ct)) return Invalid();
        if (request.DistrictId is int districtId
            && !await db.Districts.AnyAsync(d => d.Id == districtId && d.CityId == request.CityId, ct))
        {
            return Invalid();
        }
        if (await db.Categories.CountAsync(c => categoryIds.Contains(c.Id) && c.IsActive, ct) != categoryIds.Count) return Invalid();

        var conflicts = await FindConflictsAsync(request, categoryIds, ct);
        if (conflicts.Count > 0) return new RuleCreateResult(RuleCreateStatus.Conflict, 0, conflicts);

        var now = time.GetUtcNow().UtcDateTime;
        db.RoutingRules.AddRange(categoryIds.Select(categoryId => new RoutingRule
        {
            CategoryId = categoryId,
            CityId = request.CityId,
            DistrictId = request.DistrictId,
            RoadClass = request.RoadClass,
            InstitutionId = request.InstitutionId,
            CreatedAt = now
        }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Someone created a rule between the check and the save
            db.ChangeTracker.Clear();
            var raced = await FindConflictsAsync(request, categoryIds, ct);
            return new RuleCreateResult(RuleCreateStatus.Conflict, 0, raced);
        }

        return new RuleCreateResult(RuleCreateStatus.Created, categoryIds.Count, []);
    }

    /// <summary>Deletes a rule. Returns false when it does not exist.</summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var rule = await db.RoutingRules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule is null) return false;
        db.RoutingRules.Remove(rule);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<List<RuleConflict>> FindConflictsAsync(RuleCreateRequest request, List<int> categoryIds, CancellationToken ct)
    {
        var districtId = request.DistrictId;
        var roadClass = request.RoadClass;
        var existing = await db.RoutingRules.AsNoTracking()
            .Where(r => categoryIds.Contains(r.CategoryId)
                        && r.CityId == request.CityId
                        && r.DistrictId == districtId     // NULL equals NULL here: "whole city" conflicts with "whole city"
                        && r.RoadClass == roadClass)
            .OrderBy(r => r.Category.SortOrder)
            .Select(r => new { r.Category, InstitutionName = r.Institution.Name })
            .ToListAsync(ct);
        return existing.Select(r => new RuleConflict(r.Category, r.InstitutionName)).ToList();
    }

    private static RuleCreateResult Invalid() => new(RuleCreateStatus.Invalid, 0, []);
}
