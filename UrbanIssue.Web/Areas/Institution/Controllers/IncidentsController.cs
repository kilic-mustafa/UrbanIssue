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

namespace UrbanIssue.Web.Areas.Institution.Controllers;

/// <summary>
/// Requests of the signed-in institution (PROJECT_PLAN 6.7, 7.2): list, map, details with status update, transfer and messages.
/// Every query filters with <c>InstitutionId == CurrentInstitutionId</c>; the institution never comes from the request.
/// Another institution's request is reported as 404.
/// </summary>
public class IncidentsController(
    AppDbContext db,
    IncidentManagementService management,
    IStringLocalizer<SharedResource> L,
    IConfiguration config) : InstitutionBaseController
{
    // ---------------- List and map ----------------

    [HttpPost]
    public async Task<IActionResult> SetPriority(int id, IncidentPriority priority, [FromServices] IncidentTriage triage, CancellationToken ct)
    {
        // only reports of the own institution; a foreign id looks like a missing one
        if (User.GetInstitutionId() is not int own || !await triage.SetByStaffAsync(id, priority, own, ct)) return NotFound();
        this.SetToast("Priority_Saved");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? categoryId, string? status, string? from, string? to, string? sort, string? state, string? q, int page = 1, CancellationToken ct = default)
    {
        var filter = await BuildFilterAsync("list", categoryId, status, from, to, sort, state, q, ct);
        var rows = IncidentSort.Apply(Filtered(filter), filter.Sort)
            .Select(i => new IncidentRow(
                i.Id, i.Description,
                i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault(),
                CultureHelper.IsEnglish ? i.Category.NameEn : i.Category.NameTr, i.Category.Icon, i.Category.ColorKey,
                i.District.Name, i.Status, i.CreatedAt, i.Supports.Count, i.Priority, i.Summary));

        return View(new IncidentListViewModel
        {
            Incidents = await PagedList<IncidentRow>.CreateAsync(rows, page, ct),
            Filter = filter,
            InstitutionName = await InstitutionNameAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Map(int? categoryId, string? status, string? from, string? to, string? sort, string? state, string? q, CancellationToken ct = default)
    {
        var filter = await BuildFilterAsync("map", categoryId, status, from, to, sort, state, q, ct);
        return View(new IncidentMapViewModel
        {
            Filter = filter,
            InstitutionName = await InstitutionNameAsync(ct),
            DataUrl = Url.Action(nameof(MapData), new RouteValueDictionary(filter.ToRouteValues().Where(p => !string.IsNullOrEmpty(p.Value)).ToDictionary(p => p.Key, p => (object?)p.Value)))!,
            DefaultLat = config["Map:DefaultLat"] ?? "38.614",
            DefaultLng = config["Map:DefaultLng"] ?? "27.429",
            DefaultZoom = int.TryParse(config["Map:DefaultZoom"], NumberStyles.None, CultureInfo.InvariantCulture, out var zoom) ? zoom : 12
        });
    }

    /// <summary>JSON pins for the map (at most 500).</summary>
    [HttpGet]
    public async Task<IActionResult> MapData(int? categoryId, string? status, string? from, string? to, string? sort, string? state, string? q, CancellationToken ct = default)
    {
        var filter = await BuildFilterAsync("map", categoryId, status, from, to, sort, state, q, ct);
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
        // The first look of the institution moves a new request to "UnderReview" (PROJECT_PLAN 6.1)
        if (await management.MarkUnderReviewAsync(id, CurrentInstitutionId, User.GetUserId()!, ct))
        {
            this.SetToast("Manage_AutoUnderReview", "info");
        }

        var model = await BuildDetailsAsync(id, ct);
        if (model is null) return NotFound();
        model.Tab = NormalizeTab(tab);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateStatus([FromRoute] int id, [Bind(Prefix = "statusForm")] StatusFormViewModel form, CancellationToken ct = default)
    {
        if (form.Status is null) ModelState.AddModelError("statusForm.Status", L["Validation_Required"]);
        if (form.Status == IncidentStatus.Rejected && string.IsNullOrWhiteSpace(form.Note))
            ModelState.AddModelError("statusForm.Note", L["Manage_NoteRequiredMsg"]);
        if (!ModelState.IsValid) return await ShowAsync(id, "status", status: form, ct: ct);

        var result = await management.ChangeStatusAsync(id, CurrentInstitutionId, User.GetUserId()!, form.Status!.Value, form.Note, form.AfterPhoto, ct);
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
            case ManageStatus.PhotoTooLarge:
                ModelState.AddModelError("statusForm.AfterPhoto", $"{form.AfterPhoto?.FileName}: {L["Photo_TooLarge"]}");
                break;
            case ManageStatus.PhotoInvalidType:
                ModelState.AddModelError("statusForm.AfterPhoto", $"{form.AfterPhoto?.FileName}: {L["Photo_InvalidType"]}");
                break;
            default:
                ModelState.AddModelError("statusForm.Status", L["Validation_Invalid"]);
                break;
        }
        return await ShowAsync(id, "status", status: form, ct: ct);
    }

    [HttpPost]
    public async Task<IActionResult> Transfer([FromRoute] int id, [Bind(Prefix = "transferForm")] TransferFormViewModel form, CancellationToken ct = default)
    {
        if (form.TargetInstitutionId is null) ModelState.AddModelError("transferForm.TargetInstitutionId", L["Validation_Required"]);
        if (string.IsNullOrWhiteSpace(form.Note)) ModelState.AddModelError("transferForm.Note", L["Manage_NoteRequiredMsg"]);
        if (!ModelState.IsValid) return await ShowAsync(id, "transfer", transfer: form, ct: ct);

        var result = await management.TransferAsync(id, CurrentInstitutionId, User.GetUserId()!, form.TargetInstitutionId!.Value, form.Note, ct);
        switch (result.Status)
        {
            case ManageStatus.Ok:
                this.SetToast("Manage_Transferred");
                return RedirectToAction(nameof(Index)); // the request is not ours any more
            case ManageStatus.NotFound:
                return NotFound();
            case ManageStatus.NoteRequired:
                ModelState.AddModelError("transferForm.Note", L["Manage_NoteRequiredMsg"]);
                break;
            case ManageStatus.TargetInvalid:
                ModelState.AddModelError("transferForm.TargetInstitutionId", L["Validation_Invalid"]);
                break;
            default:
                ModelState.AddModelError(string.Empty, L["Validation_Invalid"]);
                break;
        }
        return await ShowAsync(id, "transfer", transfer: form, ct: ct);
    }

    [HttpPost]
    public async Task<IActionResult> SetAfterPhoto([FromRoute] int id, IFormFile? afterPhoto, CancellationToken ct = default)
    {
        if (afterPhoto is null)
        {
            this.SetToast("Validation_Required", "warn");
            return RedirectToAction(nameof(Details), new { id });
        }
        var result = await management.SetAfterPhotoAsync(id, CurrentInstitutionId, afterPhoto, ct);
        if (result.Status == ManageStatus.NotFound) return NotFound();
        this.SetToast(result.Status switch
        {
            ManageStatus.Ok => "Manage_AfterSaved",
            ManageStatus.PhotoTooLarge => "Photo_TooLarge",
            ManageStatus.PhotoInvalidType => "Photo_InvalidType",
            _ => "Validation_Invalid"
        }, result.Succeeded ? "ok" : "warn");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveAfterPhoto([FromRoute] int id, CancellationToken ct = default)
    {
        var result = await management.RemoveAfterPhotoAsync(id, CurrentInstitutionId, ct);
        if (result.Status == ManageStatus.NotFound) return NotFound();
        this.SetToast(result.Succeeded ? "Manage_AfterRemoved" : "Validation_Invalid", result.Succeeded ? "ok" : "warn");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------- Helpers ----------------

    /// <summary>Re-shows the details page after a failed form, keeping what was typed.</summary>
    private async Task<IActionResult> ShowAsync(
        int id, string tab, StatusFormViewModel? status = null, TransferFormViewModel? transfer = null,
        CancellationToken ct = default)
    {
        var model = await BuildDetailsAsync(id, ct);
        if (model is null) return NotFound();
        model.Tab = tab;
        if (status is not null) model.StatusForm = status;
        if (transfer is not null) model.TransferForm = transfer;
        return View("Details", model);
    }

    private static string NormalizeTab(string? tab) => tab is "transfer" ? tab : "status";

    /// <summary>Only the incidents of the signed-in institution.</summary>
    private IQueryable<Incident> Mine() => db.Incidents.AsNoTracking().Where(i => i.InstitutionId == CurrentInstitutionId);

    private IQueryable<Incident> Filtered(IncidentFilterViewModel filter)
    {
        var query = IncidentSort.ApplyState(Mine(), filter.State);
        if (filter.CategoryId is int categoryId) query = query.Where(i => i.CategoryId == categoryId);
        if (filter.Status is IncidentStatus status) query = query.Where(i => i.Status == status);
        query = query.CreatedBetween(filter.From, filter.To).Matching(filter.Query);
        return query;
    }

    private async Task<IncidentFilterViewModel> BuildFilterAsync(string mode, int? categoryId, string? status, string? from, string? to, string? sort, string? state, string? q, CancellationToken ct)
    {
        var english = CultureHelper.IsEnglish;
        var categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder)
            .Select(c => new SelectListItem(english ? c.NameEn : c.NameTr, c.Id.ToString(CultureInfo.InvariantCulture), c.Id == categoryId))
            .ToListAsync(ct);

        // Garbage in the query string is dropped so the page never shows a filter that is not applied
        IncidentStatus? parsedStatus = Enum.TryParse<IncidentStatus>(status, ignoreCase: true, out var s) && Enum.IsDefined(s) ? s : null;
        // The closed requests have no priority order, and a status of the other state could never match
        var parsedState = IncidentSort.NormalizeState(state);
        var parsedSort = parsedState == IncidentSort.StateSolved ? IncidentSort.Newest : IncidentSort.Normalize(sort);
        if (parsedStatus is { } picked && StatusHelper.IsOpen(picked) != (parsedState == IncidentSort.StateActive)) parsedStatus = null;
        return new IncidentFilterViewModel
        {
            Mode = mode,
            CategoryId = categories.Any(c => c.Selected) ? categoryId : null,
            Status = parsedStatus,
            Sort = parsedSort,
            State = parsedState,
            From = IncidentSearch.Field(from),
            To = IncidentSearch.Field(to),
            Query = IncidentSearch.Normalize(q),
            Categories = categories
        };
    }

    private Task<string> InstitutionNameAsync(CancellationToken ct)
        => db.Institutions.AsNoTracking().Where(i => i.Id == CurrentInstitutionId).Select(i => i.Name).FirstAsync(ct);

    private async Task<IncidentDetailsViewModel?> BuildDetailsAsync(int id, CancellationToken ct)
    {
        var incident = await Mine()
            .Include(i => i.Category).Include(i => i.City).Include(i => i.District).Include(i => i.Citizen)
            .Include(i => i.Photos)
            .Include(i => i.History).ThenInclude(h => h.User).ThenInclude(u => u.Institution)
            .Include(i => i.History).ThenInclude(h => h.FromInstitution)
            .Include(i => i.History).ThenInclude(h => h.ToInstitution)
            .Include(i => i.Messages).ThenInclude(m => m.Sender)
            .AsSplitQuery()
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null) return null;

        var userId = User.GetUserId();
        var usesRoadClass = await db.RoutingRules.AnyAsync(r => r.CategoryId == incident.CategoryId && r.RoadClass != null, ct);
        var targets = await db.Institutions.AsNoTracking()
            .Where(i => i.IsActive && i.Id != CurrentInstitutionId)
            .OrderBy(i => i.Name)
            .Select(i => new SelectListItem(i.Name, i.Id.ToString(CultureInfo.InvariantCulture)))
            .ToListAsync(ct);

        return new IncidentDetailsViewModel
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
            Photos = incident.Photos.OrderBy(p => p.Type).ThenBy(p => p.Id).Select(p => new PhotoItem(p.FilePath, p.Type)).ToList(),
            CitizenName = incident.Citizen.FullName,
            CitizenEmail = incident.Citizen.Email ?? string.Empty,
            CitizenPhone = incident.Citizen.PhoneNumber,
            Timeline = TimelineBuilder.Build(incident, L, showNotes: true),
            Messages = incident.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new MessageItem(m.Sender.FullName, m.IsFromInstitution, m.SenderId == userId, m.Body, m.CreatedAt)).ToList(),
            TransferTargets = targets
        };
    }
}
