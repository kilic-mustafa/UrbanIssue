using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Explore;
using UrbanIssue.Web.ViewModels.Incidents;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Explore (PROJECT_PLAN 6.5): the public feed, the map and the public detail page of public incidents; anybody may look.
/// Support and comment endpoints need a citizen. Private incidents never appear here (404 by link).
/// </summary>
public class ExploreController(
    AppDbContext db,
    ExploreService explore,
    IncidentDetailsService details,
    IncidentReportService reports,
    IncidentCommentService comments,
    IConfiguration configuration,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    private static readonly StringComparer TurkishOrder = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: false);

    /// <summary>The feed: cards of the chosen tab and filters, twelve at a time ("take" grows by a page with "load more").</summary>
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Index(string? tab, int? district, int? category, string? sort, int take = ExploreService.PageSize, CancellationToken ct = default)
    {
        var model = await NewModelAsync(tab, district, category, sort, ct);
        model.Take = ExploreService.NormalizeTake(take);
        var (cards, total) = await explore.GetFeedAsync(Filter(model), model.Take, User.GetUserId(), ct);
        model.Total = total;
        model.Cards = cards.Select(c => c.ToViewModel(Url.Action(nameof(Details), new { id = c.Id })!)).ToList();
        return View(model);
    }

    /// <summary>The same filters on a map; the pins link to the public detail pages.</summary>
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Map(string? tab, int? district, int? category, string? sort, CancellationToken ct = default)
    {
        var model = await NewModelAsync(tab, district, category, sort, ct);
        model.IsMap = true;
        var (pins, total) = await explore.GetPinsAsync(Filter(model), ct);
        var english = CultureHelper.IsEnglish;
        model.Total = total;
        model.Pins = pins.Select(p => new ExplorePinViewModel(p.Id, p.Latitude, p.Longitude, StatusHelper.Tone(p.Status), p.Icon,
            english ? p.NameEn : p.NameTr, Shorten(p.Description, 90), localizer[StatusHelper.ResourceKey(p.Status)].Value, Url.Action(nameof(Details), new { id = p.Id })!)).ToList();
        model.Map = new MapSettings(
            configuration.GetValue("Map:DefaultLat", 38.614),
            configuration.GetValue("Map:DefaultLng", 27.429),
            configuration.GetValue("Map:DefaultZoom", 12),
            configuration.GetSection("Map:Bounds").Get<MapBounds>() ?? MapBounds.Manisa);
        return View(model);
    }

    /// <summary>Public detail page of a public incident (any status). A private or unknown incident is a 404 (6.4).</summary>
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await details.GetPublicAsync(id, User.GetUserId(), ct);
        if (model is null) return NotFound();
        var similar = await explore.GetSimilarAsync(id, User.GetUserId(), ExploreService.SimilarCount, ct);
        model.Similar = similar.Select(c => c.ToViewModel(Url.Action(nameof(Details), new { id = c.Id })!)).ToList();
        return View(model);
    }

    private ExploreFilter Filter(ExploreViewModel model) => new(model.Tab, model.DistrictId, model.CategoryId, model.Sort);

    private async Task<ExploreViewModel> NewModelAsync(string? tab, int? district, int? category, string? sort, CancellationToken ct)
    {
        var english = CultureHelper.IsEnglish;
        var city = await db.Cities.AsNoTracking().OrderBy(c => c.Name).Select(c => c.Name).FirstOrDefaultAsync(ct);
        var districts = await db.Districts.AsNoTracking().ToListAsync(ct);
        var categories = await db.Categories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.SortOrder).ToListAsync(ct);
        return new ExploreViewModel
        {
            Tab = string.Equals(tab, "solved", StringComparison.OrdinalIgnoreCase) ? ExploreTab.Solved : ExploreTab.Open,
            Sort = string.Equals(sort, "top", StringComparison.OrdinalIgnoreCase) ? ExploreSort.Top : ExploreSort.New,
            DistrictId = district is > 0 ? district : null,
            CategoryId = category is > 0 ? category : null,
            CityName = city ?? string.Empty,
            Districts = districts.OrderBy(d => d.Name, TurkishOrder).Select(d => new DistrictOption(d.Id, d.Name)).ToList(),
            Categories = categories.Select(c => new CategoryOption(c.Id, english ? c.NameEn : c.NameTr, c.Icon, c.ColorKey)).ToList()
        };
    }

    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd() + "…";

    /// <summary>Gives or takes back a support. JSON: <c>{ supported, count }</c>; 409 with <c>{ reason }</c> for a closed incident.</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> Support(int id, CancellationToken ct)
    {
        var result = await reports.ToggleSupportAsync(id, User.GetUserId()!, ct);
        return result.Outcome switch
        {
            SupportOutcome.NotFound => NotFound(),
            SupportOutcome.Closed => Conflict(new { reason = "closed", count = result.Count }),
            _ => Json(new { supported = result.Outcome == SupportOutcome.Added, count = result.Count })
        };
    }

    /// <summary>Adds a public comment, then goes back to the page the form was on (the incident page of its owner or the public page).</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> Comment(int id, string? body, string? returnUrl, CancellationToken ct)
    {
        switch (await comments.AddAsync(User.GetUserId()!, id, body, ct))
        {
            case CommentOutcome.NotFound:
                return NotFound();
            case CommentOutcome.Added:
                this.SetToast("Detail_CommentAdded");
                break;
            default:
                this.SetToast("Validation_Required", "warn");
                break;
        }
        return BackToIncident(id, returnUrl);
    }

    /// <summary>Deletes the signed-in citizen's own comment.</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> DeleteComment(int id, string? returnUrl, CancellationToken ct)
    {
        var (outcome, incidentId) = await comments.DeleteOwnAsync(User.GetUserId()!, id, ct);
        if (outcome != CommentOutcome.Deleted) return NotFound();
        this.SetToast("Detail_CommentDeleted", "info");
        return BackToIncident(incidentId!.Value, returnUrl);
    }

    /// <summary>Only a local address is followed; otherwise the public page of the incident. The comments tab is opened.</summary>
    private IActionResult BackToIncident(int incidentId, string? returnUrl)
    {
        var target = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : $"/Explore/Details/{incidentId}";
        return LocalRedirect(target.Split('#')[0] + "#comments");
    }
}
