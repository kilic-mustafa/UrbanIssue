using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>Routing rules: filtered list, bulk create (an institution's area of responsibility), delete.</summary>
public class RoutingRulesController(AppDbContext db, RoutingRuleAdminService rules, IStringLocalizer<SharedResource> L)
    : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        int? institutionId, int? categoryId, string? district, string? road, int page = 1, CancellationToken ct = default)
    {
        IQueryable<RoutingRule> query = db.RoutingRules.AsNoTracking();
        if (institutionId is int institution) query = query.Where(r => r.InstitutionId == institution);
        if (categoryId is int category) query = query.Where(r => r.CategoryId == category);

        if (district == "all")
            query = query.Where(r => r.DistrictId == null);
        else if (int.TryParse(district, NumberStyles.None, CultureInfo.InvariantCulture, out var districtId))
            query = query.Where(r => r.DistrictId == districtId);
        else
            district = null; // ignore garbage so the page never shows a filter that is not applied

        if (road == "any")
            query = query.Where(r => r.RoadClass == null);
        else if (Enum.TryParse<RoadClass>(road, ignoreCase: true, out var roadClass) && Enum.IsDefined(roadClass))
            query = query.Where(r => r.RoadClass == roadClass);
        else
            road = null;

        var ordered = query
            .OrderBy(r => r.Institution.Name)
            .ThenBy(r => r.District == null ? string.Empty : r.District.Name)
            .ThenBy(r => r.Category.SortOrder)
            .ToRows();

        var english = CultureHelper.IsEnglish;
        var model = new RuleListViewModel
        {
            Rules = await PagedList<RuleRowViewModel>.CreateAsync(ordered, page, ct),
            InstitutionId = institutionId,
            CategoryId = categoryId,
            District = district,
            Road = road,
            Institutions = await db.Institutions.AsNoTracking().OrderBy(i => i.Name)
                .Select(i => new SelectListItem(i.Name, i.Id.ToString(CultureInfo.InvariantCulture), i.Id == institutionId)).ToListAsync(ct),
            Categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder)
                .Select(c => new SelectListItem(english ? c.NameEn : c.NameTr, c.Id.ToString(CultureInfo.InvariantCulture), c.Id == categoryId)).ToListAsync(ct),
            Districts = await db.Districts.AsNoTracking().OrderBy(d => d.Name)
                .Select(d => new SelectListItem(d.Name, d.Id.ToString(CultureInfo.InvariantCulture), district == d.Id.ToString(CultureInfo.InvariantCulture))).ToListAsync(ct)
        };
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? institutionId, string? returnUrl, CancellationToken ct = default)
    {
        var model = new RuleFormViewModel { InstitutionId = institutionId, InstitutionFixed = institutionId is not null, ReturnUrl = returnUrl };
        await FillAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(RuleFormViewModel model, CancellationToken ct = default)
    {
        model.CategoryIds ??= [];
        if (model.CategoryIds.Count == 0) ModelState.AddModelError(string.Empty, L["Admin_RuleFormInvalid"]);

        if (ModelState.IsValid)
        {
            var result = await rules.CreateAsync(new RuleCreateRequest(
                model.InstitutionId!.Value, model.CityId!.Value, model.DistrictId, model.RoadClass, model.CategoryIds), ct);

            switch (result.Status)
            {
                case RuleCreateStatus.Created:
                    this.SetToast("Admin_RulesCreated", args: new { n = result.Count });
                    return RedirectToLocalOr(model.ReturnUrl, nameof(Index));
                case RuleCreateStatus.Conflict:
                    model.Conflicts = result.Conflicts
                        .Select(c => new ConflictRow(StatusHelper.CategoryName(c.Category), c.InstitutionName)).ToList();
                    break;
                default:
                    ModelState.AddModelError(string.Empty, L["Admin_RuleFormInvalid"]);
                    break;
            }
        }

        await FillAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Delete([FromRoute] int id, string? returnUrl, CancellationToken ct = default)
    {
        if (!await rules.DeleteAsync(id, ct)) return NotFound();
        this.SetToast("Admin_RuleDeleted", "info");
        return RedirectToLocalOr(returnUrl, nameof(Index));
    }

    /// <summary>Fills the option lists of the form (after a GET and after a failed POST).</summary>
    private async Task FillAsync(RuleFormViewModel model, CancellationToken ct)
    {
        var english = CultureHelper.IsEnglish;
        model.Institutions = await db.InstitutionOptionsAsync(model.InstitutionId, ct: ct);

        // The institution page opens this form with the institution fixed (shown as a card instead of a select box)
        model.FixedInstitutionName = model.InstitutionFixed ? model.Institutions.FirstOrDefault(i => i.Selected)?.Text : null;
        model.InstitutionFixed = model.FixedInstitutionName is not null;

        model.Cities = await db.Cities.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(CultureInfo.InvariantCulture), c.Id == model.CityId)).ToListAsync(ct);
        if (model.CityId is null && model.Cities.Count == 1)
        {
            model.CityId = int.Parse(model.Cities[0].Value, CultureInfo.InvariantCulture);
            model.Cities[0].Selected = true;
        }

        model.Districts = await db.Districts.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => new RuleDistrictOption(d.Id, d.CityId, d.Name)).ToListAsync(ct);
        model.Categories = await db.Categories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.SortOrder)
            .Select(c => new RuleCategoryOption(c.Id, english ? c.NameEn : c.NameTr, c.Icon, c.ColorKey)).ToListAsync(ct);
    }
}
