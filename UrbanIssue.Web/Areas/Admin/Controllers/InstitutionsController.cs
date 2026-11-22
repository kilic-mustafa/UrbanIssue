using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>Institutions: list, details (users + areas of responsibility), create / edit with logo, activate / deactivate.</summary>
public class InstitutionsController(AppDbContext db, InstitutionAdminService institutions, IStringLocalizer<SharedResource> L)
    : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var query = db.Institutions.AsNoTracking()
            .OrderBy(i => i.Name)
            .Select(i => new InstitutionListItem(
                i.Id, i.Name, i.Description, i.LogoPath, i.ContactEmail, i.ContactPhone,
                i.Users.Count,
                i.RoutingRules.Count,
                db.Incidents.Count(x => x.InstitutionId == i.Id
                                        && x.Status != IncidentStatus.Solved && x.Status != IncidentStatus.Rejected),
                i.IsActive));
        return View(new InstitutionListViewModel { Institutions = await PagedList<InstitutionListItem>.CreateAsync(query, page, ct) });
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int id, CancellationToken ct = default)
    {
        var institution = await db.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        if (institution is null) return NotFound();

        var incidents = db.Incidents.AsNoTracking().Where(x => x.InstitutionId == id);
        var stats = new InstitutionStats(
            await incidents.CountAsync(ct),
            await incidents.CountAsync(x => x.Status != IncidentStatus.Solved && x.Status != IncidentStatus.Rejected, ct),
            await incidents.CountAsync(x => x.Status == IncidentStatus.Solved, ct),
            await incidents.Where(x => x.Rating != null).AverageAsync(x => (double?)x.Rating, ct));

        var users = await db.Users.AsNoTracking()
            .Where(u => u.InstitutionId == id)
            .OrderBy(u => u.FullName)
            .Select(u => new InstitutionUserRow(u.Id, u.FullName, u.Email!, u.IsActive))
            .ToListAsync(ct);

        var rules = await db.RoutingRules.AsNoTracking()
            .Where(r => r.InstitutionId == id)
            .OrderBy(r => r.District == null ? string.Empty : r.District.Name)
            .ThenBy(r => r.Category.SortOrder)
            .ToRows()
            .ToListAsync(ct);

        return View(new InstitutionDetailsViewModel
        {
            Id = institution.Id,
            Name = institution.Name,
            Description = institution.Description,
            ContactEmail = institution.ContactEmail,
            ContactPhone = institution.ContactPhone,
            LogoPath = institution.LogoPath,
            IsActive = institution.IsActive,
            CreatedAt = institution.CreatedAt,
            Stats = stats,
            Users = users,
            Rules = rules
        });
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new InstitutionFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(InstitutionFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View("Form", model);

        var result = await institutions.SaveAsync(null, ToInput(model), model.Logo, model.RemoveLogo, ct);
        if (!result.Succeeded)
        {
            AddError(model, result.Status);
            return View("Form", model);
        }

        this.SetToast("Common_Saved");
        return RedirectToAction(nameof(Details), new { id = result.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id, CancellationToken ct = default)
    {
        var institution = await db.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        if (institution is null) return NotFound();

        return View("Form", new InstitutionFormViewModel
        {
            Id = institution.Id,
            CurrentLogoPath = institution.LogoPath,
            Name = institution.Name,
            Description = institution.Description,
            ContactEmail = institution.ContactEmail,
            ContactPhone = institution.ContactPhone
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, InstitutionFormViewModel model, CancellationToken ct = default)
    {
        var logoPath = await db.Institutions.AsNoTracking().Where(i => i.Id == id).Select(i => new { i.LogoPath }).FirstOrDefaultAsync(ct);
        if (logoPath is null) return NotFound();
        model.Id = id;
        model.CurrentLogoPath = logoPath.LogoPath;

        if (!ModelState.IsValid) return View("Form", model);

        var result = await institutions.SaveAsync(id, ToInput(model), model.Logo, model.RemoveLogo, ct);
        if (result.Status == InstitutionSaveStatus.NotFound) return NotFound();
        if (!result.Succeeded)
        {
            AddError(model, result.Status);
            return View("Form", model);
        }

        this.SetToast("Common_Saved");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Toggle([FromRoute] int id, bool active, string? returnUrl, CancellationToken ct = default)
    {
        if (!await institutions.SetActiveAsync(id, active, ct)) return NotFound();
        this.SetToast(active ? "Admin_Activated" : "Admin_Deactivated", "info");
        return RedirectToLocalOr(returnUrl, nameof(Index));
    }

    private static InstitutionInput ToInput(InstitutionFormViewModel m) => new(m.Name, m.Description, m.ContactEmail, m.ContactPhone);

    private void AddError(InstitutionFormViewModel model, InstitutionSaveStatus status)
    {
        switch (status)
        {
            case InstitutionSaveStatus.NameTaken:
                ModelState.AddModelError(nameof(model.Name), L["Admin_InstNameTaken"]);
                break;
            // The resource texts continue a sentence ("dosya 5 MB'tan büyük."), so the file name comes first
            case InstitutionSaveStatus.LogoTooLarge:
                ModelState.AddModelError(nameof(model.Logo), $"{model.Logo?.FileName}: {L["Photo_TooLarge"]}");
                break;
            case InstitutionSaveStatus.LogoInvalidType:
                ModelState.AddModelError(nameof(model.Logo), $"{model.Logo?.FileName}: {L["Photo_InvalidType"]}");
                break;
            default:
                ModelState.AddModelError(string.Empty, L["Validation_Invalid"]);
                break;
        }
    }
}
