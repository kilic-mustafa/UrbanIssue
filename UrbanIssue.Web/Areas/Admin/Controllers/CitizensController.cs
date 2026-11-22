using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>
/// Citizens (PROJECT_PLAN 7.3): list with search, details with the reported incidents, reset the password, activate / deactivate.
/// Only users in the Citizen role are reachable here (<see cref="CitizenAdminService"/>); any other id is a 404.
/// </summary>
public class CitizensController(
    AppDbContext db, CitizenAdminService citizens, IStringLocalizer<SharedResource> L) : AdminBaseController
{
    private const int MaxQueryLength = 100;
    private const int MaxIncidentsShown = 100;

    [HttpGet]
    public async Task<IActionResult> Index(string? q, int page = 1, CancellationToken ct = default)
    {
        var query = citizens.Citizens().AsNoTracking();
        var text = q?.Trim();
        if (text is { Length: > MaxQueryLength }) text = text[..MaxQueryLength];
        if (!string.IsNullOrEmpty(text))
        {
            // "%", "_" and "\" typed by the admin are searched literally
            var pattern = "%" + text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern, "\\") || EF.Functions.ILike(u.Email!, pattern, "\\"));
        }

        var rows = query.OrderBy(u => u.FullName).ThenBy(u => u.Email)
            .Select(u => new CitizenListItem(
                u.Id, u.FullName, u.Email!, u.PhoneNumber, db.Incidents.Count(i => i.CitizenId == u.Id), u.CreatedAt, u.IsActive));

        return View(new CitizenListViewModel
        {
            Citizens = await PagedList<CitizenListItem>.CreateAsync(rows, page, ct),
            Query = string.IsNullOrEmpty(text) ? null : text
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] string id, CancellationToken ct = default)
    {
        var user = await citizens.FindAsync(id, ct);
        if (user is null) return NotFound();

        var incidents = await db.Incidents.AsNoTracking()
            .Where(i => i.CitizenId == id)
            .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            .Take(MaxIncidentsShown)
            .Select(i => new CitizenIncidentRow(
                i.Id, i.Description,
                i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault(),
                i.Category.Icon, i.Category.ColorKey, i.Status, i.CreatedAt))
            .ToListAsync(ct);

        return View(new CitizenDetailsViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Phone = user.PhoneNumber,
            CreatedAt = user.CreatedAt,
            IsActive = user.IsActive,
            Incidents = incidents,
            IncidentCount = await db.Incidents.CountAsync(i => i.CitizenId == id, ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword([FromRoute] string id, CancellationToken ct = default)
    {
        var user = await citizens.FindAsync(id, ct);
        return user is null ? NotFound() : View(new ResetPasswordViewModel { Id = user.Id, FullName = user.FullName, Email = user.Email! });
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword([FromRoute] string id, ResetPasswordViewModel model, CancellationToken ct = default)
    {
        var user = await citizens.FindAsync(id, ct);
        if (user is null) return NotFound();

        model.Id = user.Id;
        model.FullName = user.FullName;
        model.Email = user.Email!;
        if (!ModelState.IsValid) return View(model);

        var result = await citizens.ResetPasswordAsync(id, model.NewPassword, ct);
        if (result.Status == UserSaveStatus.NotFound) return NotFound();
        if (!result.Succeeded)
        {
            if (result.Errors.Count == 0) ModelState.AddModelError(string.Empty, L["Identity_Default"]);
            foreach (var error in result.Errors) ModelState.AddModelError(nameof(model.NewPassword), error.Description);
            return View(model);
        }

        this.SetToast("Admin_PasswordReset");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Toggle([FromRoute] string id, bool active, string? returnUrl, CancellationToken ct = default)
    {
        var result = await citizens.SetActiveAsync(id, active, ct);
        if (result.Status == UserSaveStatus.NotFound) return NotFound();

        this.SetToast(active ? "Admin_Activated" : "Admin_UserDeactivated", "info");
        return RedirectToLocalOr(returnUrl, nameof(Index));
    }
}
