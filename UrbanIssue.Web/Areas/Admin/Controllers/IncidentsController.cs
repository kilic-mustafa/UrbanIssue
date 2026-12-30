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
using UrbanIssue.Web.ViewModels.Institution;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>
/// All incidents for the admin (PROJECT_PLAN 7.3): list with the "Unassigned" queue, map, details, assigning an institution,
/// changing the status and the visibility, deleting an incident and deleting a comment.
/// </summary>
public class IncidentsController(
    AppDbContext db,
    IncidentAdminService management,
    IStringLocalizer<SharedResource> L,
    IConfiguration config) : AdminBaseController
{
    [HttpPost]
    public async Task<IActionResult> SetPriority(int id, IncidentPriority priority, [FromServices] IncidentTriage triage, CancellationToken ct)
    {
        if (!await triage.SetByStaffAsync(id, priority, null, ct)) return NotFound();
        this.SetToast("Priority_Saved");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------- List and map ----------------

    [HttpGet]
    public async Task<IActionResult> Index(string? tab, int? institutionId, int? categoryId, string? status, string? sort, string? state, string? q, string? from, string? to, int page = 1, CancellationToken ct = default)
    {
        var filter = await BuildFilterAsync("list", tab, institutionId, categoryId, status, sort, state, q, from, to, ct);
        var rows = IncidentSort.Apply(Filtered(filter), filter.Sort)
            .Select(i => new AdminIncidentRow(
                i.Id, i.Description,
                i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault(),
                CultureHelper.IsEnglish ? i.Category.NameEn : i.Category.NameTr, i.Category.Icon, i.Category.ColorKey,
                i.District.Name, i.InstitutionId, i.Institution != null ? i.Institution.Name : null,
                i.Institution != null ? i.Institution.LogoPath : null, i.IsPublic, i.Status, i.CreatedAt, i.Supports.Count, i.Priority, i.Summary));

        return View(new AdminIncidentListViewModel
        {
            Incidents = await PagedList<AdminIncidentRow>.CreateAsync(rows, page, ct),
            Filter = filter
        });
    }

    [HttpGet]
    public async Task<IActionResult> Map(string? tab, int? institutionId, int? categoryId, string? status, string? sort, string? state, string? q, string? from, string? to, CancellationToken ct = default)
    {
        var filter = await BuildFilterAsync("map", tab, institutionId, categoryId, status, sort, state, q, from, to, ct);
        var values = filter.ToRouteValues().Where(p => !string.IsNullOrEmpty(p.Value)).ToDictionary(p => p.Key, p => (object?)p.Value);
        return View(new AdminIncidentMapViewModel
        {
            Filter = filter,
            DataUrl = Url.Action(nameof(MapData), new RouteValueDictionary(values))!,
            DefaultLat = config["Map:DefaultLat"] ?? "38.614",
            DefaultLng = config["Map:DefaultLng"] ?? "27.429",
            DefaultZoom = int.TryParse(config["Map:DefaultZoom"], NumberStyles.None, CultureInfo.InvariantCulture, out var zoom) ? zoom : 12
        });
    }

    /// <summary>JSON pins for the map (at most 500).</summary>
    [HttpGet]
    public async Task<IActionResult> MapData(string? tab, int? institutionId, int? categoryId, string? status, string? sort, string? state, string? q, string? from, string? to, CancellationToken ct = default)
    {
        var filter = await BuildFilterAsync("map", tab, institutionId, categoryId, status, sort, state, q, from, to, ct);
        var english = CultureHelper.IsEnglish;
        var items = await Filtered(filter)
            .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            .Take(500)
            .Select(i => new
            {
                i.Id, i.Latitude, i.Longitude, i.Description, i.Status,
                Category = english ? i.Category.NameEn : i.Category.NameTr, i.Category.Icon, Tone = i.Category.ColorKey
            })
            .ToListAsync(ct);

        return Json(items.Select(i => new MapPin(
            i.Id, i.Latitude, i.Longitude, i.Category, i.Icon, StatusHelper.Tone(i.Status), i.Status.ToString(),
            L[StatusHelper.ResourceKey(i.Status)].Value,
            i.Description.Length > 90 ? i.Description[..90] + "…" : i.Description,
            Url.Action(nameof(Details), new { id = i.Id })!)));
    }

    // ---------------- Details ----------------

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int id, string? tab, CancellationToken ct = default)
    {
        var model = await BuildDetailsAsync(id, ct);
        if (model is null) return NotFound();
        model.Tab = NormalizeTab(tab, model.IsUnassigned);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Assign([FromRoute] int id, [Bind(Prefix = "assignForm")] AssignFormViewModel form, CancellationToken ct = default)
    {
        if (form.InstitutionId is null) ModelState.AddModelError("assignForm.InstitutionId", L["Validation_Required"]);
        if (!ModelState.IsValid) return await ShowAsync(id, "assign", assign: form, ct: ct);

        var result = await management.AssignAsync(id, User.GetUserId()!, form.InstitutionId!.Value, form.Note, ct);
        switch (result.Status)
        {
            case ManageStatus.Ok:
                var name = await db.Institutions.AsNoTracking().Where(i => i.Id == form.InstitutionId).Select(i => i.Name).FirstAsync(ct);
                this.SetToast("Admin_Assigned", args: new { inst = name });
                return RedirectToAction(nameof(Details), new { id, tab = "status" });
            case ManageStatus.NotFound:
                return NotFound();
            case ManageStatus.TargetInvalid:
                ModelState.AddModelError("assignForm.InstitutionId", L["Validation_Invalid"]);
                break;
            default:
                ModelState.AddModelError("assignForm.InstitutionId", L["Admin_AssignNotPossible"]);
                break;
        }
        return await ShowAsync(id, "assign", assign: form, ct: ct);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateStatus([FromRoute] int id, [Bind(Prefix = "statusForm")] AdminStatusFormViewModel form, CancellationToken ct = default)
    {
        if (form.Status is null) ModelState.AddModelError("statusForm.Status", L["Validation_Required"]);
        if (form.Status == IncidentStatus.Rejected && string.IsNullOrWhiteSpace(form.Note))
            ModelState.AddModelError("statusForm.Note", L["Manage_NoteRequiredMsg"]);
        if (!ModelState.IsValid) return await ShowAsync(id, "status", status: form, ct: ct);

        var result = await management.ChangeStatusAsync(id, User.GetUserId()!, form.Status!.Value, form.Note, ct);
        switch (result.Status)
        {
            case ManageStatus.Ok:
                this.SetToast("Manage_Updated", args: new { status = L[StatusHelper.ResourceKey(form.Status.Value)].Value });
                return RedirectToAction(nameof(Details), new { id, tab = "status" });
            case ManageStatus.NotFound:
                return NotFound();
            case ManageStatus.NoteRequired:
                ModelState.AddModelError("statusForm.Note", L["Manage_NoteRequiredMsg"]);
                break;
            case ManageStatus.InvalidTransition:
                ModelState.AddModelError("statusForm.Status", L["Admin_SameStatus"]);
                break;
            default:
                ModelState.AddModelError("statusForm.Status", L["Validation_Invalid"]);
                break;
        }
        return await ShowAsync(id, "status", status: form, ct: ct);
    }

    [HttpPost]
    public async Task<IActionResult> SetVisibility([FromRoute] int id, bool isPublic, CancellationToken ct = default)
    {
        var result = await management.SetVisibilityAsync(id, isPublic, ct);
        if (result.Status == ManageStatus.NotFound) return NotFound();
        if (result.Succeeded) this.SetToast("Admin_VisibilityChanged", "info");
        return RedirectToAction(nameof(Details), new { id, tab = "other" });
    }

    [HttpPost]
    public async Task<IActionResult> Delete([FromRoute] int id, CancellationToken ct = default)
    {
        var result = await management.DeleteAsync(id, ct);
        if (result.Status == ManageStatus.NotFound) return NotFound();
        this.SetToast("Admin_Deleted", "info");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Both ids come from the route; a comment of another incident is not found.</summary>
    [HttpPost("Admin/Incidents/DeleteComment/{id:int}/{commentId:int}")]
    public async Task<IActionResult> DeleteComment([FromRoute] int id, [FromRoute] int commentId, CancellationToken ct = default)
    {
        var result = await management.DeleteCommentAsync(id, commentId, ct);
        if (result.Status == ManageStatus.NotFound) return NotFound();
        this.SetToast("Detail_CommentDeleted", "info");
        return RedirectToAction(nameof(Details), new { id, tab = "other" });
    }

    // ---------------- Helpers ----------------

    /// <summary>Re-shows the details page after a failed form, keeping what was typed.</summary>
    private async Task<IActionResult> ShowAsync(
        int id, string tab, AssignFormViewModel? assign = null, AdminStatusFormViewModel? status = null, CancellationToken ct = default)
    {
        var model = await BuildDetailsAsync(id, ct);
        if (model is null) return NotFound();
        model.Tab = tab;
        if (assign is not null) model.AssignForm = assign;
        if (status is not null) model.StatusForm = status;
        return View("Details", model);
    }

    private static string NormalizeTab(string? tab, bool unassigned)
        => tab is "assign" or "status" or "other" ? tab : unassigned ? "assign" : "status";

    private IQueryable<Incident> Filtered(AdminIncidentFilterViewModel filter)
    {
        var query = IncidentSort.ApplyState(db.Incidents.AsNoTracking(), filter.State);
        if (filter.IsUnassignedTab) query = query.Where(i => i.InstitutionId == null);
        else if (filter.InstitutionId is int institutionId) query = query.Where(i => i.InstitutionId == institutionId);
        if (filter.CategoryId is int categoryId) query = query.Where(i => i.CategoryId == categoryId);
        if (filter.Status is IncidentStatus status) query = query.Where(i => i.Status == status);
        return query.CreatedBetween(filter.From, filter.To).Matching(filter.Query);
    }

    private async Task<AdminIncidentFilterViewModel> BuildFilterAsync(
        string mode, string? tab, int? institutionId, int? categoryId, string? status, string? sort, string? state, string? q, string? from, string? to, CancellationToken ct)
    {
        var english = CultureHelper.IsEnglish;
        var categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder)
            .Select(c => new SelectListItem(english ? c.NameEn : c.NameTr, c.Id.ToString(CultureInfo.InvariantCulture), c.Id == categoryId))
            .ToListAsync(ct);
        var institutions = await db.Institutions.AsNoTracking().OrderBy(i => i.Name)
            .Select(i => new SelectListItem(i.Name, i.Id.ToString(CultureInfo.InvariantCulture), i.Id == institutionId))
            .ToListAsync(ct);

        // Garbage in the query string is dropped so the page never shows a filter that is not applied
        var unassignedTab = string.Equals(tab, AdminIncidentFilterViewModel.TabUnassigned, StringComparison.OrdinalIgnoreCase);
        IncidentStatus? parsedStatus = Enum.TryParse<IncidentStatus>(status, ignoreCase: true, out var s) && Enum.IsDefined(s) ? s : null;
        // The closed requests have no priority order, and a status of the other state could never match
        var parsedState = IncidentSort.NormalizeState(state);
        var parsedSort = parsedState == IncidentSort.StateSolved ? IncidentSort.Newest : IncidentSort.Normalize(sort);
        if (parsedStatus is { } picked && StatusHelper.IsOpen(picked) != (parsedState == IncidentSort.StateActive)) parsedStatus = null;
        return new AdminIncidentFilterViewModel
        {
            Mode = mode,
            Tab = unassignedTab ? AdminIncidentFilterViewModel.TabUnassigned : AdminIncidentFilterViewModel.TabAll,
            InstitutionId = !unassignedTab && institutions.Any(i => i.Selected) ? institutionId : null,
            CategoryId = categories.Any(c => c.Selected) ? categoryId : null,
            Status = parsedStatus,
            Sort = parsedSort,
            State = parsedState,
            From = IncidentSearch.Field(from),
            To = IncidentSearch.Field(to),
            Query = IncidentSearch.Normalize(q),
            UnassignedCount = await db.Incidents.CountAsync(i => i.InstitutionId == null, ct),
            Institutions = institutions,
            Categories = categories
        };
    }

    private async Task<AdminIncidentDetailsViewModel?> BuildDetailsAsync(int id, CancellationToken ct)
    {
        var incident = await db.Incidents.AsNoTracking()
            .Include(i => i.Category).Include(i => i.City).Include(i => i.District).Include(i => i.Citizen).Include(i => i.Institution)
            .Include(i => i.Photos)
            .Include(i => i.History).ThenInclude(h => h.User).ThenInclude(u => u.Institution)
            .Include(i => i.History).ThenInclude(h => h.FromInstitution)
            .Include(i => i.History).ThenInclude(h => h.ToInstitution)
            .Include(i => i.Comments).ThenInclude(c => c.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null) return null;

        var usesRoadClass = await db.RoutingRules.AnyAsync(r => r.CategoryId == incident.CategoryId && r.RoadClass != null, ct);
        var targets = await db.Institutions.AsNoTracking()
            .Where(i => i.IsActive && i.Id != incident.InstitutionId)
            .OrderBy(i => i.Name)
            .Select(i => new SelectListItem(i.Name, i.Id.ToString(CultureInfo.InvariantCulture)))
            .ToListAsync(ct);

        return new AdminIncidentDetailsViewModel
        {
            Id = incident.Id,
            CategoryName = StatusHelper.CategoryName(incident.Category),
            CategoryIcon = incident.Category.Icon,
            CategoryTone = incident.Category.ColorKey,
            Status = incident.Status,
            CreatedAt = incident.CreatedAt,
            UpdatedAt = incident.UpdatedAt,
            Address = incident.Address,
            CityName = incident.City.Name,
            DistrictName = incident.District.Name,
            Latitude = incident.Latitude.ToString("0.00000", CultureInfo.InvariantCulture),
            Longitude = incident.Longitude.ToString("0.00000", CultureInfo.InvariantCulture),
            RoadClass = usesRoadClass ? incident.RoadClass : null,
            IsPublic = incident.IsPublic,
            SupportCount = await db.Supports.CountAsync(s => s.IncidentId == incident.Id, ct),
            Description = incident.Description,
            Priority = incident.Priority,
            Summary = incident.Summary,
            SuggestedInstitution = incident.SuggestedInstitutionId is int hint && hint != incident.InstitutionId
                ? targets.FirstOrDefault(t => t.Value == hint.ToString(CultureInfo.InvariantCulture))?.Text : null,
            Photos = incident.Photos.OrderBy(p => p.Type).ThenBy(p => p.Id).Select(p => new PhotoItem(p.FilePath, p.Type)).ToList(),
            InstitutionId = incident.InstitutionId,
            InstitutionName = incident.Institution?.Name,
            InstitutionLogoPath = incident.Institution?.LogoPath,
            CitizenId = incident.CitizenId,
            CitizenName = incident.Citizen.FullName,
            CitizenEmail = incident.Citizen.Email ?? string.Empty,
            CitizenPhone = incident.Citizen.PhoneNumber,
            Timeline = TimelineBuilder.Build(incident, L, showNotes: true),
            Comments = incident.Comments.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                .Select(c => new CommentItem(c.Id, c.User.FullName, c.Body, c.CreatedAt)).ToList(),
            MessageCount = await db.Messages.CountAsync(m => m.IncidentId == id, ct),
            AssignTargets = targets
        };
    }
}
