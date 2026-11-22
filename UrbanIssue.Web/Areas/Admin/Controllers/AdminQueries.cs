using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>Queries shared by several admin controllers (rule rows, select lists).</summary>
internal static class AdminQueries
{
    /// <summary>Projects rules to list rows. Category names are chosen in the current language inside the query.</summary>
    public static IQueryable<RuleRowViewModel> ToRows(this IQueryable<RoutingRule> rules)
    {
        var english = CultureHelper.IsEnglish;
        return rules.Select(r => new RuleRowViewModel(
            r.Id,
            english ? r.Category.NameEn : r.Category.NameTr,
            r.Category.Icon,
            r.Category.ColorKey,
            r.City.Name,
            r.District != null ? r.District.Name : null,
            r.RoadClass,
            r.Institution.Name,
            r.CreatedAt));
    }

    /// <summary>Active institutions for a select box. <paramref name="alsoInclude"/> keeps a record's current institution even if it is inactive now.</summary>
    public static async Task<List<SelectListItem>> InstitutionOptionsAsync(
        this AppDbContext db, int? selected, int? alsoInclude = null, CancellationToken ct = default)
    {
        var institutions = await db.Institutions.AsNoTracking()
            .Where(i => i.IsActive || i.Id == alsoInclude)
            .OrderBy(i => i.Name)
            .Select(i => new { i.Id, i.Name })
            .ToListAsync(ct);
        return institutions
            .Select(i => new SelectListItem(i.Name, i.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), i.Id == selected))
            .ToList();
    }
}
