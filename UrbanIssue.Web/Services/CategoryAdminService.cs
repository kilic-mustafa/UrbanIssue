using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Services;

public enum CategorySaveStatus
{
    Ok,
    NotFound,
    InstitutionInvalid
}

public record CategoryInput(string NameTr, string NameEn, string Icon, string ColorKey, int? DefaultInstitutionId);

public record CategorySaveResult(CategorySaveStatus Status, int? Id = null)
{
    public bool Succeeded => Status == CategorySaveStatus.Ok;
}

/// <summary>
/// Admin side of categories (PROJECT_PLAN 5.1, 7.3): create, edit (names, icon, tone, coordinator institution),
/// move up / down and activate / deactivate. Categories are never deleted.
/// </summary>
public class CategoryAdminService(AppDbContext db)
{
    /// <summary>The theme tone keys a category can use (PROJECT_PLAN 5.1).</summary>
    public static readonly string[] ColorKeys = ["blue", "coral", "sun", "mint", "violet"];

    public async Task<CategorySaveResult> SaveAsync(int? id, CategoryInput input, CancellationToken ct = default)
    {
        Category category;
        if (id is null)
        {
            var last = await db.Categories.MaxAsync(c => (int?)c.SortOrder, ct) ?? 0;
            category = new Category { SortOrder = last + 1 };
            db.Categories.Add(category);
        }
        else
        {
            var existing = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (existing is null) return new CategorySaveResult(CategorySaveStatus.NotFound);
            category = existing;
        }

        // The coordinator must be an active institution. Keeping the current one is fine even if it was deactivated since.
        if (input.DefaultInstitutionId is int institutionId
            && institutionId != category.DefaultInstitutionId
            && !await db.Institutions.AnyAsync(i => i.Id == institutionId && i.IsActive, ct))
        {
            if (id is null) db.Categories.Remove(category);
            return new CategorySaveResult(CategorySaveStatus.InstitutionInvalid);
        }

        category.NameTr = input.NameTr.Trim();
        category.NameEn = input.NameEn.Trim();
        category.Icon = input.Icon.Trim();
        category.ColorKey = input.ColorKey;
        category.DefaultInstitutionId = input.DefaultInstitutionId;

        await db.SaveChangesAsync(ct);
        return new CategorySaveResult(CategorySaveStatus.Ok, category.Id);
    }

    /// <summary>Swaps the category with its neighbour. Sort numbers are renumbered 1..n so ties cannot build up.</summary>
    /// <returns>False when the category does not exist.</returns>
    public async Task<bool> MoveAsync(int id, bool up, CancellationToken ct = default)
    {
        var ordered = await db.Categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync(ct);
        var index = ordered.FindIndex(c => c.Id == id);
        if (index < 0) return false;

        var target = up ? index - 1 : index + 1;
        if (target >= 0 && target < ordered.Count)
        {
            (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        }
        for (var i = 0; i < ordered.Count; i++) ordered[i].SortOrder = i + 1;

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SetActiveAsync(int id, bool active, CancellationToken ct = default)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null) return false;
        category.IsActive = active;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
