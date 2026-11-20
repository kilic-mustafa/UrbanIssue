using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Incidents;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Citizen incidents: the report wizard, the "sent" screen and (task M1, next slices) the list and details.
/// Every incident query here must filter with <c>i.CitizenId == currentUserId</c> (PROJECT_PLAN 6.7).
/// </summary>
[Authorize(Roles = AppRoles.Citizen)]
public class IncidentsController(
    AppDbContext db,
    IncidentReportService reports,
    IncidentMessageService messages,
    IConfiguration configuration,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    private static readonly StringComparer TurkishOrder = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: false);

    public const int PageSize = 10;

    // ---------------- my incidents ----------------

    /// <summary>"Sorunlarım": the citizen's own incidents, newest first, with a status filter and paging.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(string? status, int page = 1, CancellationToken ct = default)
    {
        var userId = User.GetUserId()!;
        var filter = Enum.TryParse<IncidentStatus>(status, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : (IncidentStatus?)null;

        var perStatus = await db.Incidents.AsNoTracking().Where(i => i.CitizenId == userId)
            .GroupBy(i => i.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = Enum.GetValues<IncidentStatus>().ToDictionary(s => s, s => perStatus.FirstOrDefault(x => x.Status == s)?.Count ?? 0);

        var query = db.Incidents.AsNoTracking().Where(i => i.CitizenId == userId);
        if (filter is not null) query = query.Where(i => i.Status == filter);
        var filtered = filter is null ? counts.Values.Sum() : counts[filter.Value];

        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered / (double)PageSize));
        page = Math.Clamp(page, 1, pageCount);

        var rows = await query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(i => new
            {
                i.Id, i.Description, i.Status, i.IsPublic, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, Tone = i.Category.ColorKey,
                InstitutionName = i.Institution != null ? i.Institution.Name : null, i.UpdatedAt,
                Cover = i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault()
            })
            .ToListAsync(ct);

        var english = CultureHelper.IsEnglish;
        var fullName = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? string.Empty;

        return View(new MyIncidentsViewModel
        {
            FirstName = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? fullName,
            TotalCount = counts.Values.Sum(),
            OpenCount = counts.Where(c => StatusHelper.IsOpen(c.Key)).Sum(c => c.Value),
            Status = filter,
            StatusCounts = counts,
            Page = page,
            PageCount = pageCount,
            FilteredCount = filtered,
            From = filtered == 0 ? 0 : (page - 1) * PageSize + 1,
            To = (page - 1) * PageSize + rows.Count,
            Items = rows.Select(r => new MyIncidentRow(r.Id, r.Description, r.Status, r.IsPublic, english ? r.NameEn : r.NameTr, r.Icon, r.Tone,
                r.InstitutionName, r.UpdatedAt, r.Cover)).ToList()
        });
    }

    // ---------------- details ----------------

    /// <summary>Details of the citizen's own incident. Anyone else's incident is a 404 (PROJECT_PLAN 6.7).</summary>
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var userId = User.GetUserId()!;
        var incident = await db.Incidents.AsNoTracking().AsSplitQuery()
            .Include(i => i.Category).Include(i => i.Institution).Include(i => i.Photos)
            .Include(i => i.History).ThenInclude(h => h.User).ThenInclude(u => u.Institution)
            .Include(i => i.History).ThenInclude(h => h.FromInstitution)
            .Include(i => i.History).ThenInclude(h => h.ToInstitution)
            .Include(i => i.Messages).ThenInclude(m => m.Sender).ThenInclude(u => u.Institution)
            .FirstOrDefaultAsync(i => i.Id == id && i.CitizenId == userId, ct);
        if (incident is null) return NotFound();

        var photos = incident.Photos.OrderBy(p => p.Id).ToList();
        return View(new IncidentDetailsViewModel
        {
            Id = incident.Id,
            Status = incident.Status,
            IsPublic = incident.IsPublic,
            CategoryName = StatusHelper.CategoryName(incident.Category),
            CategoryIcon = incident.Category.Icon,
            CategoryTone = incident.Category.ColorKey,
            Description = incident.Description,
            Address = incident.Address,
            Latitude = incident.Latitude,
            Longitude = incident.Longitude,
            CreatedAt = incident.CreatedAt,
            Rating = incident.Rating,
            FeedbackComment = incident.FeedbackComment,
            InstitutionId = incident.InstitutionId,
            InstitutionName = incident.Institution?.Name,
            InstitutionLogoPath = incident.Institution?.LogoPath,
            Photos = photos.Where(p => p.Type == PhotoType.Before).Concat(photos.Where(p => p.Type == PhotoType.After))
                .Select(p => new DetailPhoto(p.FilePath, p.Type == PhotoType.After)).ToList(),
            Timeline = TimelineBuilder.Build(incident, localizer, showNotes: true),
            Messages = incident.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new ChatMessage(!m.IsFromInstitution,
                    m.IsFromInstitution ? m.Sender.Institution?.Name ?? localizer["Role_InstitutionUser"].Value : localizer["Chat_You"].Value,
                    m.Body, m.CreatedAt)).ToList()
        });
    }

    /// <summary>Rating and comment for the citizen's own solved incident; once only.</summary>
    [HttpPost]
    public async Task<IActionResult> Feedback(int id, int rating, string? comment, CancellationToken ct)
    {
        switch (await reports.GiveFeedbackAsync(User.GetUserId()!, id, rating, comment, ct))
        {
            case FeedbackOutcome.NotFound:
                return NotFound();
            case FeedbackOutcome.Saved:
                this.SetToast("Feedback_Saved");
                break;
            case FeedbackOutcome.AlreadyGiven:
                this.SetToast("Feedback_Thanks", "info");
                break;
            case FeedbackOutcome.Invalid:
                this.SetToast("Feedback_RatingRequired", "warn");
                break;
            default:
                this.SetToast("Validation_Invalid", "warn");
                break;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Writes to the institution of the citizen's own incident, then returns to the conversation.</summary>
    [HttpPost]
    public async Task<IActionResult> Message(int id, string? body, CancellationToken ct)
    {
        switch (await messages.SendFromCitizenAsync(User.GetUserId()!, id, body, ct))
        {
            case SendMessageOutcome.NotFound:
                return NotFound();
            case SendMessageOutcome.Sent:
                this.SetToast("Chat_Sent");
                break;
            case SendMessageOutcome.NoInstitution:
                this.SetToast("Chat_NoInstitution", "warn");
                break;
            default:
                this.SetToast("Validation_Required", "warn");
                break;
        }
        return Redirect(Url.Action(nameof(Details), new { id }) + "#messages");
    }

    // ---------------- report wizard ----------------

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) => View(await FillPageAsync(new CreateIncidentViewModel(), ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateIncidentViewModel model, CancellationToken ct)
    {
        // coordinates and road class are plain text in the form (see CreateIncidentViewModel)
        if (!TryParseCoordinate(model.Latitude, out var latitude)) ModelState.AddModelError(nameof(model.Latitude), localizer["Validation_Invalid"]);
        if (!TryParseCoordinate(model.Longitude, out var longitude)) ModelState.AddModelError(nameof(model.Longitude), localizer["Validation_Invalid"]);
        if (!RoadClassHelper.TryParse(model.RoadClass, out var roadClass)) ModelState.AddModelError(nameof(model.RoadClass), localizer["Validation_Invalid"]);

        if (!ModelState.IsValid) return await ShowAgainAsync(model, localizer["Wizard_ErrorRetry"], ct);

        var request = new NewIncident(model.CategoryId!.Value, model.Description, model.IsPublic, latitude, longitude, model.Address,
            model.CityId!.Value, model.DistrictId!.Value, roadClass, model.Photos);
        var result = await reports.CreateAsync(User.GetUserId()!, request, ct);

        return result.Succeeded
            ? RedirectToAction(nameof(Created), new { id = result.Incident!.Id })
            : await ShowAgainAsync(model, await ErrorTextAsync(result, ct), ct);
    }

    private static bool TryParseCoordinate(string? text, out double value)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private async Task<string> ErrorTextAsync(CreateIncidentResult result, CancellationToken ct) => result.Error switch
    {
        CreateIncidentError.DescriptionInvalid => localizer["Wizard_ErrorDescription"],
        CreateIncidentError.AddressInvalid => localizer["Wizard_ErrorAddress"],
        CreateIncidentError.CategoryNotFound => localizer["Wizard_ErrorCategory"],
        CreateIncidentError.PlaceNotFound => localizer["Wizard_ErrorPlace"],
        CreateIncidentError.OutsideServiceArea => localizer.Named("Wizard_OutOfArea", new { cities = await CityNamesAsync(ct) }),
        CreateIncidentError.NoPhoto or CreateIncidentError.TooManyPhotos => localizer["Wizard_ErrorPhotoCount"],
        CreateIncidentError.PhotoInvalid => result.PhotoProblem == PhotoValidationResult.TooLarge ? localizer["Photo_TooLarge"] : localizer["Photo_InvalidType"],
        _ => localizer["Wizard_ErrorRetry"]
    };

    /// <summary>The files cannot be sent back to the browser, so the wizard opens again with the text fields filled and says why.</summary>
    private async Task<IActionResult> ShowAgainAsync(CreateIncidentViewModel model, string message, CancellationToken ct)
    {
        model.ErrorMessage = message;
        return View(nameof(Create), await FillPageAsync(model, ct));
    }

    private async Task<string> CityNamesAsync(CancellationToken ct) => string.Join(", ", await db.Cities.AsNoTracking().OrderBy(c => c.Name).Select(c => c.Name).ToListAsync(ct));

    private async Task<CreateIncidentViewModel> FillPageAsync(CreateIncidentViewModel model, CancellationToken ct)
    {
        var english = CultureHelper.IsEnglish;
        model.Categories = (await db.Categories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.SortOrder).ToListAsync(ct))
            .Select(c => new CategoryOption(c.Id, english ? c.NameEn : c.NameTr, c.Icon, c.ColorKey)).ToList();

        var cities = await db.Cities.AsNoTracking().Include(c => c.Districts).OrderBy(c => c.Name).ToListAsync(ct);
        model.Cities = cities.Select(c => new CityOption(c.Id, c.Name,
            c.Districts.OrderBy(d => d.Name, TurkishOrder).Select(d => new DistrictOption(d.Id, d.Name)).ToList())).ToList();

        model.Map = new MapSettings(
            configuration.GetValue("Map:DefaultLat", 38.614),
            configuration.GetValue("Map:DefaultLng", 27.429),
            configuration.GetValue("Map:DefaultZoom", 12),
            configuration.GetSection("Map:Bounds").Get<MapBounds>() ?? MapBounds.Manisa);
        return model;
    }

    // ---------------- after the wizard ----------------

    /// <summary>"Gönderildi" screen. Only the owner can open it.</summary>
    [HttpGet]
    public async Task<IActionResult> Created(int id, CancellationToken ct)
    {
        var userId = User.GetUserId()!;
        var model = await db.Incidents.AsNoTracking()
            .Where(i => i.Id == id && i.CitizenId == userId)
            .Select(i => new CreatedViewModel(i.Id, i.Institution != null ? i.Institution.Name : null, i.Institution != null ? i.Institution.LogoPath : null, i.InstitutionId))
            .FirstOrDefaultAsync(ct);
        return model is null ? NotFound() : View(model);
    }

    /// <summary>"Desteğin kaydedildi" screen after "Destekle" in the duplicate hint. Only for someone who supports that public incident.</summary>
    [HttpGet]
    public async Task<IActionResult> Supported(int id, CancellationToken ct)
    {
        var userId = User.GetUserId()!;
        var english = CultureHelper.IsEnglish;
        var incident = await db.Incidents.AsNoTracking()
            .Where(i => i.Id == id && i.IsPublic && i.Supports.Any(s => s.UserId == userId))
            .Select(i => new
            {
                i.Id, CategoryNameTr = i.Category.NameTr, CategoryNameEn = i.Category.NameEn, i.Category.Icon, Tone = i.Category.ColorKey,
                i.Address, i.Status, SupportCount = i.Supports.Count
            })
            .FirstOrDefaultAsync(ct);
        if (incident is null) return NotFound();

        return View(new SupportSavedViewModel(incident.Id, english ? incident.CategoryNameEn : incident.CategoryNameTr, incident.Icon, incident.Tone,
            incident.Address, incident.Status, incident.SupportCount));
    }
}
