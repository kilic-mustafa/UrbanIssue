using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Incidents;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.ViewModels.Explore;

/// <summary>One pin of the Explore map (already localized; serialized to JSON for explore-map.js).</summary>
public record ExplorePinViewModel(int Id, double Lat, double Lng, string Tone, string Icon, string Category, string Description, string Status, string Url);

/// <summary>Model of the Explore feed and map pages (PROJECT_PLAN 6.5). The filters travel in the query string, so every state has a link.</summary>
public class ExploreViewModel
{
    public ExploreTab Tab { get; set; }
    public int? DistrictId { get; set; }
    public int? CategoryId { get; set; }
    public ExploreSort Sort { get; set; }

    /// <summary>How many cards the feed shows (a multiple of the page size).</summary>
    public int Take { get; set; } = ExploreService.PageSize;

    /// <summary>All matches of the filter (the map may show fewer pins).</summary>
    public int Total { get; set; }
    public bool IsMap { get; set; }
    public string CityName { get; set; } = string.Empty;

    public List<IssueCardViewModel> Cards { get; set; } = [];
    public List<DistrictOption> Districts { get; set; } = [];
    public List<CategoryOption> Categories { get; set; } = [];

    public List<ExplorePinViewModel> Pins { get; set; } = [];
    public MapSettings Map { get; set; } = null!;

    public bool HasMore => Cards.Count < Total;

    /// <summary>
    /// Query-string values of a link to this page with the current filters. Defaults are left out so the addresses stay short.
    /// <paramref name="tab"/> replaces the current tab; <paramref name="take"/> (more than one page) is added for "load more".
    /// </summary>
    public Dictionary<string, string?> Route(ExploreTab? tab = null, int? take = null)
    {
        var effectiveTab = tab ?? Tab;
        var values = new Dictionary<string, string?>();
        if (effectiveTab == ExploreTab.Solved) values["tab"] = "solved";
        if (DistrictId is int district) values["district"] = district.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (CategoryId is int category) values["category"] = category.ToString(System.Globalization.CultureInfo.InvariantCulture);
        // the sort selector exists on the active tab only
        if (effectiveTab == ExploreTab.Open && Sort == ExploreSort.Top) values["sort"] = "top";
        if (take is > ExploreService.PageSize) values["take"] = take.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return values;
    }
}
