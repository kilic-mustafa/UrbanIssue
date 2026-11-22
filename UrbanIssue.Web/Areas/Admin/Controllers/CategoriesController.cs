using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>Categories: list (hand ordered, so not paged), create / edit with coordinator institution, move, activate / deactivate.</summary>
public class CategoriesController(AppDbContext db, CategoryAdminService categories, IStringLocalizer<SharedResource> L)
    : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var rows = await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new
            {
                c.Id, c.NameTr, c.NameEn, c.Icon, c.ColorKey, c.IsActive, c.DefaultInstitutionId,
                DefaultName = c.DefaultInstitution != null ? c.DefaultInstitution.Name : null,
                DefaultLogo = c.DefaultInstitution != null ? c.DefaultInstitution.LogoPath : null,
                IncidentCount = db.Incidents.Count(i => i.CategoryId == c.Id)
            })
            .ToListAsync(ct);

        var items = rows.Select((c, index) => new CategoryListItem(
            c.Id, c.NameTr, c.NameEn, c.Icon, c.ColorKey, c.IsActive,
            c.DefaultName, c.DefaultLogo, c.DefaultInstitutionId, c.IncidentCount,
            IsFirst: index == 0, IsLast: index == rows.Count - 1)).ToList();
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct = default)
        => View("Form", new CategoryFormViewModel { Institutions = await db.InstitutionOptionsAsync(null, ct: ct) });

    [HttpPost]
    public async Task<IActionResult> Create(CategoryFormViewModel model, CancellationToken ct = default)
    {
        model.Institutions = await db.InstitutionOptionsAsync(model.DefaultInstitutionId, ct: ct);
        if (!ModelState.IsValid) return View("Form", model);

        var result = await categories.SaveAsync(null, ToInput(model), ct);
        if (!result.Succeeded)
        {
            AddError(model, result.Status);
            return View("Form", model);
        }

        this.SetToast("Common_Saved");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id, CancellationToken ct = default)
    {
        var category = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null) return NotFound();

        return View("Form", new CategoryFormViewModel
        {
            Id = category.Id,
            NameTr = category.NameTr,
            NameEn = category.NameEn,
            Icon = category.Icon,
            ColorKey = category.ColorKey,
            DefaultInstitutionId = category.DefaultInstitutionId,
            Institutions = await db.InstitutionOptionsAsync(category.DefaultInstitutionId, category.DefaultInstitutionId, ct)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, CategoryFormViewModel model, CancellationToken ct = default)
    {
        var currentInstitution = await db.Categories.AsNoTracking().Where(c => c.Id == id)
            .Select(c => new { c.DefaultInstitutionId }).FirstOrDefaultAsync(ct);
        if (currentInstitution is null) return NotFound();

        model.Id = id;
        model.Institutions = await db.InstitutionOptionsAsync(model.DefaultInstitutionId, currentInstitution.DefaultInstitutionId, ct);
        if (!ModelState.IsValid) return View("Form", model);

        var result = await categories.SaveAsync(id, ToInput(model), ct);
        if (result.Status == CategorySaveStatus.NotFound) return NotFound();
        if (!result.Succeeded)
        {
            AddError(model, result.Status);
            return View("Form", model);
        }

        this.SetToast("Common_Saved");
        return RedirectToAction(nameof(Index));
    }

    /// <param name="direction">"up" or "down"; anything else counts as "down".</param>
    [HttpPost]
    public async Task<IActionResult> Move([FromRoute] int id, string direction, CancellationToken ct = default)
    {
        if (!await categories.MoveAsync(id, string.Equals(direction, "up", StringComparison.Ordinal), ct)) return NotFound();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Toggle([FromRoute] int id, bool active, CancellationToken ct = default)
    {
        if (!await categories.SetActiveAsync(id, active, ct)) return NotFound();
        this.SetToast(active ? "Admin_Activated" : "Admin_Deactivated", "info");
        return RedirectToAction(nameof(Index));
    }

    private static CategoryInput ToInput(CategoryFormViewModel m)
        => new(m.NameTr, m.NameEn, m.Icon, m.ColorKey, m.DefaultInstitutionId);

    private void AddError(CategoryFormViewModel model, CategorySaveStatus status)
    {
        if (status == CategorySaveStatus.InstitutionInvalid)
            ModelState.AddModelError(nameof(model.DefaultInstitutionId), L["Validation_Invalid"]);
        else
            ModelState.AddModelError(string.Empty, L["Validation_Invalid"]);
    }
}
