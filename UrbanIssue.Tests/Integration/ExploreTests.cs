using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>Explore: the feed, the map and the public detail page (PROJECT_PLAN 6.4, 6.5, 8.3). Rows added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public partial class ExploreTests(AppFactory factory) : IAsyncLifetime
{
    private const string NoteMarker = "explore-test-note ";
    private readonly List<int> _created = [];
    private readonly List<int> _categories = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await factory.WithDbAsync(async db =>
        {
            db.IncidentHistories.RemoveRange(await db.IncidentHistories.Where(h => h.Note != null && h.Note.StartsWith(NoteMarker)).ToListAsync());
            db.Incidents.RemoveRange(await db.Incidents.Where(i => _created.Contains(i.Id)).ToListAsync());
            await db.SaveChangesAsync();
            db.Categories.RemoveRange(await db.Categories.Where(c => _categories.Contains(c.Id)).ToListAsync());
            await db.SaveChangesAsync();
        });
    }

    private static async Task<string> BodyAsync(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    private Task<HttpClient> CitizenAsync() => HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

    private async Task<string> FeedAsync(string query = "", HttpClient? client = null) => await BodyAsync(await (client ?? factory.CreateBrowser()).GetAsync("/Explore" + query));

    private static readonly IncidentStatus[] OpenStatuses = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    [GeneratedRegex("href=\"/Explore/Details/(\\d+)\" class=\"ui-card ui-card-hover issue-card\"")]
    private static partial Regex CardLinkPattern();

    private static List<int> CardIds(string html) => CardLinkPattern().Matches(html).Select(m => int.Parse(m.Groups[1].Value)).ToList();

    private async Task<int> AddIncidentAsync(IncidentStatus status, bool isPublic, string? email = null, int? categoryId = null, double latitude = 38.45, double longitude = 27.95)
    {
        var id = await factory.WithDbAsync(async db =>
        {
            var owner = await db.Users.SingleAsync(u => u.Email == (email ?? AppFactory.CitizenEmail));
            var category = categoryId is int wanted ? await db.Categories.SingleAsync(c => c.Id == wanted) : await db.Categories.OrderBy(c => c.SortOrder).FirstAsync();
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            var incident = new Incident
            {
                CitizenId = owner.Id, CategoryId = category.Id, CityId = district.CityId, DistrictId = district.Id, Description = "explore test incident",
                Address = "x", Latitude = latitude, Longitude = longitude, Status = status, IsPublic = isPublic,
                SolvedAt = status == IncidentStatus.Solved ? DateTime.UtcNow : null
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            return incident.Id;
        });
        _created.Add(id);
        return id;
    }

    // ---------------- the feed ----------------

    [Fact]
    public async Task Anybody_sees_the_feed_with_open_public_incidents_newest_first()
    {
        var expected = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status))
            .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).Select(i => i.Id).ToListAsync());
        var privateIds = await factory.WithDbAsync(db => db.Incidents.Where(i => !i.IsPublic).Select(i => i.Id).ToListAsync());

        var html = await FeedAsync();

        Assert.Contains($"{expected.Count} sonuç", html);
        Assert.Contains("Yalnızca açık sorunlar", html);
        var ids = CardIds(html);
        Assert.Equal(expected.Take(ExploreService.PageSize).ToList(), ids);
        foreach (var id in privateIds) Assert.DoesNotContain($"/Explore/Details/{id}\"", html);
        Assert.Contains("id=\"exSort\"", html);
        Assert.Contains("data-vote=", html);   // the support pill of a card
    }

    [Fact]
    public async Task The_solved_tab_lists_only_solved_incidents_most_recently_solved_first_and_has_no_sort_selector()
    {
        var expected = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && i.Status == IncidentStatus.Solved)
            .OrderByDescending(i => i.SolvedAt).ThenByDescending(i => i.Id).Select(i => i.Id).ToListAsync());

        var html = await FeedAsync("?tab=solved");

        Assert.Equal(expected.Take(ExploreService.PageSize).ToList(), CardIds(html));
        Assert.Contains("Yalnızca çözülen sorunlar", html);
        Assert.DoesNotContain("id=\"exSort\"", html);
    }

    [Fact]
    public async Task The_sort_selector_can_order_by_support_count()
    {
        var expected = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status))
            .OrderByDescending(i => i.Supports.Count).ThenByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).Select(i => i.Id).ToListAsync());

        var html = await FeedAsync("?sort=top");

        Assert.Equal(expected.Take(ExploreService.PageSize).ToList(), CardIds(html));
        Assert.Contains("<option value=\"top\" selected", html);
    }

    [Fact]
    public async Task Rejected_incidents_are_in_neither_tab_but_open_by_link()
    {
        var id = await AddIncidentAsync(IncidentStatus.Rejected, true);

        Assert.DoesNotContain($"/Explore/Details/{id}\"", await FeedAsync("?take=240"));
        Assert.DoesNotContain($"/Explore/Details/{id}\"", await FeedAsync("?tab=solved&take=240"));
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateBrowser().GetAsync($"/Explore/Details/{id}")).StatusCode);
    }

    [Fact]
    public async Task The_district_and_category_filters_narrow_the_feed_and_are_kept_in_the_links()
    {
        var (districtId, categoryId, expected) = await factory.WithDbAsync(async db =>
        {
            var sample = await db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status)).OrderBy(i => i.Id).FirstAsync();
            var ids = await db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status) && i.DistrictId == sample.DistrictId && i.CategoryId == sample.CategoryId)
                .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).Select(i => i.Id).ToListAsync();
            return (sample.DistrictId, sample.CategoryId, ids);
        });

        var html = await FeedAsync($"?district={districtId}&category={categoryId}");

        Assert.Contains($"{expected.Count} sonuç", html);
        Assert.Equal(expected.Take(ExploreService.PageSize).ToList(), CardIds(html));
        // the tab and view switches keep the other filters
        Assert.Contains($"href=\"/Explore?tab=solved&amp;district={districtId}&amp;category={categoryId}\"", html);
        Assert.Contains($"href=\"/Explore/Map?district={districtId}&amp;category={categoryId}\"", html);
        Assert.Contains($"<option value=\"{districtId}\" selected", html);
    }

    [Fact]
    public async Task Load_more_grows_the_feed_by_one_page_of_twelve()
    {
        var total = await factory.WithDbAsync(db => db.Incidents.CountAsync(i => i.IsPublic && OpenStatuses.Contains(i.Status)));
        // make sure there is more than one page
        for (var i = total; i < ExploreService.PageSize + 3; i++) await AddIncidentAsync(IncidentStatus.New, true);
        total = Math.Max(total, ExploreService.PageSize + 3);

        var first = await FeedAsync();
        var second = await FeedAsync("?take=24");

        Assert.Equal(ExploreService.PageSize, CardIds(first).Count);
        Assert.Contains("id=\"exMore\"", first);
        Assert.Contains("href=\"/Explore?take=24\"", first);
        Assert.Equal(Math.Min(24, total), CardIds(second).Count);
        Assert.Equal(CardIds(first), CardIds(second).Take(ExploreService.PageSize).ToList());   // the same order, more cards
        Assert.Equal(total <= 24, !second.Contains("id=\"exMore\""));
    }

    [Theory]
    [InlineData(-5, 12)]
    [InlineData(0, 12)]
    [InlineData(1, 12)]
    [InlineData(12, 12)]
    [InlineData(13, 24)]
    [InlineData(100, 108)]
    [InlineData(1_000_000, 240)]
    public void The_number_of_cards_is_a_page_multiple_with_an_upper_limit(int requested, int expected)
        => Assert.Equal(expected, ExploreService.NormalizeTake(requested));

    [Fact]
    public async Task A_filter_without_matches_shows_the_empty_state()
    {
        var districtId = await factory.WithDbAsync(db => db.Districts.Where(d => !db.Incidents.Any(i => i.DistrictId == d.Id)).OrderBy(d => d.Id).Select(d => d.Id).FirstAsync());
        var categoryId = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.Id).Select(c => c.Id).LastAsync());
        await factory.WithDbAsync(async db =>
        {
            // a combination nobody uses
            var used = await db.Incidents.Where(i => i.DistrictId == districtId && i.CategoryId == categoryId).AnyAsync();
            Assert.False(used, "pick another combination for this test");
        });

        var html = await FeedAsync($"?district={districtId}&category={categoryId}");

        Assert.Contains("0 sonuç", html);
        Assert.Contains("Sonuç bulunamadı", html);
        Assert.DoesNotContain("id=\"exCards\"", html);
    }

    // ---------------- the map ----------------

    [Fact]
    public async Task The_map_has_a_pin_for_every_public_open_incident_and_none_for_private_ones()
    {
        var expected = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status)).Select(i => i.Id).ToListAsync());
        var privateIds = await factory.WithDbAsync(db => db.Incidents.Where(i => !i.IsPublic).Select(i => i.Id).ToListAsync());

        var html = await BodyAsync(await factory.CreateBrowser().GetAsync("/Explore/Map"));

        var json = Regex.Match(html, "<script type=\"application/json\" id=\"map-pins\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        using var pins = JsonDocument.Parse(System.Net.WebUtility.HtmlDecode(json));
        var ids = pins.RootElement.EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(expected.Order().ToList(), ids.Order().ToList());
        Assert.DoesNotContain(ids, privateIds.Contains);
        Assert.All(pins.RootElement.EnumerateArray(), p => Assert.Equal($"/Explore/Details/{p.GetProperty("id").GetInt32()}", p.GetProperty("url").GetString()));
        Assert.Contains("id=\"exMap\"", html);
        Assert.Contains("/js/explore-map.js", html);
        Assert.Contains("dot-InProgress", html);   // the legend
    }

    [Fact]
    public async Task The_map_uses_the_same_tabs_and_filters()
    {
        var solved = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && i.Status == IncidentStatus.Solved).Select(i => i.Id).ToListAsync());

        var html = await BodyAsync(await factory.CreateBrowser().GetAsync("/Explore/Map?tab=solved"));

        var json = Regex.Match(html, "<script type=\"application/json\" id=\"map-pins\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        using var pins = JsonDocument.Parse(System.Net.WebUtility.HtmlDecode(json));
        Assert.Equal(solved.Order().ToList(), pins.RootElement.EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).Order().ToList());
    }

    // ---------------- the public detail page ----------------

    [Fact]
    public async Task A_visitor_sees_the_public_page_with_the_short_name_and_a_login_prompt_for_comments()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Citizen).Include(i => i.Category)
            .Where(i => i.IsPublic && OpenStatuses.Contains(i.Status) && i.Citizen.Email == AppFactory.CitizenEmail).OrderBy(i => i.Id).FirstAsync());

        var html = await BodyAsync(await factory.CreateBrowser().GetAsync($"/Explore/Details/{incident.Id}"));

        Assert.Contains("Elif Y.", html);
        Assert.DoesNotContain(incident.Citizen.Email!, html);   // neither e-mail nor phone is ever shown
        Assert.DoesNotContain("Elif Yılmaz", html);
        // support and share sit right under the photos (before the tabs), not in a sticky bar at the end
        Assert.True(html.IndexOf("class=\"ba-header\"", StringComparison.Ordinal) < html.IndexOf("class=\"detail-bar\"", StringComparison.Ordinal)
                    && html.IndexOf("class=\"detail-bar\"", StringComparison.Ordinal) < html.IndexOf("class=\"seg detail-tabs\"", StringComparison.Ordinal), "the action row is between the photos and the tabs");
        Assert.Contains($"id=\"supBtn\" data-vote=\"{incident.Id}\"", html);
        Assert.Contains("data-share", html);
        Assert.Contains("Paylaş", html);
        Assert.Contains("Yorum yapmak ve desteklemek için giriş yapın.", html);
        Assert.Contains("/Account/Login?returnUrl=%2FExplore%2FDetails%2F" + incident.Id, html);
        Assert.Contains("\"role\":\"guest\"", html);
        Assert.Contains("data-dtab=\"comments\"", html);
        Assert.DoesNotContain("btn-mine", html);   // "go to my report" is for the owner
        var stripAt = html.IndexOf("class=\"status-strip", StringComparison.Ordinal);
        Assert.True(stripAt > 0 && stripAt < html.IndexOf("id=\"baHeader\"", StringComparison.Ordinal), "the status strip sits above the photos");
        Assert.DoesNotContain("Görünürlük", html);  // the visibility row belongs to the own page
        Assert.DoesNotContain("id=\"cmForm\"", html);
    }

    [Fact]
    public async Task A_citizen_sees_the_comment_form_and_the_owner_also_a_link_to_the_own_page()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Citizen)
            .Where(i => i.IsPublic && OpenStatuses.Contains(i.Status) && i.Citizen.Email == AppFactory.CitizenEmail).OrderBy(i => i.Id).FirstAsync());
        using var owner = await CitizenAsync();
        using var other = await HttpHelpers.SignedInClientAsync(factory, "mert@example.com", AppFactory.DemoPassword);

        var ownerHtml = await BodyAsync(await owner.GetAsync($"/Explore/Details/{incident.Id}"));
        var otherHtml = await BodyAsync(await other.GetAsync($"/Explore/Details/{incident.Id}"));

        foreach (var html in new[] { ownerHtml, otherHtml })
        {
            Assert.Contains("id=\"cmForm\"", html);
            Assert.Contains("\"role\":\"citizen\"", html);
        }
        Assert.Contains($"href=\"/Incidents/Details/{incident.Id}\"", ownerHtml);
        Assert.Contains("btn-mine", ownerHtml);
        Assert.True(ownerHtml.IndexOf("btn-mine", StringComparison.Ordinal) > ownerHtml.IndexOf("data-dpanel=\"history\"", StringComparison.Ordinal), "go to my report is at the end of the body");
        Assert.DoesNotContain("btn-mine", otherHtml);
        Assert.DoesNotContain("class=\"detail-stack\"", otherHtml);
    }

    [Fact]
    public async Task An_institution_user_may_look_but_not_support_or_comment()
    {
        var id = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status)).OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());
        using var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var response = await institution.GetAsync($"/Explore/Details/{id}");
        var html = await BodyAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"role\":\"other\"", html);
        Assert.Contains("Destek ve yorum yalnızca vatandaş hesaplarına açıktır", WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("id=\"cmForm\"", html);
    }

    [Fact]
    public async Task A_private_or_unknown_incident_is_a_404_for_everybody_even_its_owner()
    {
        var privateId = await factory.WithDbAsync(db => db.Incidents.Where(i => !i.IsPublic && i.Citizen.Email == AppFactory.CitizenEmail).Select(i => i.Id).FirstAsync());
        using var owner = await CitizenAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateBrowser().GetAsync($"/Explore/Details/{privateId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/Explore/Details/{privateId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateBrowser().GetAsync("/Explore/Details/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateBrowser().GetAsync("/Explore/Details/0")).StatusCode);
    }

    [Fact]
    public async Task The_public_page_hides_the_institution_notes_that_the_owner_sees()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && i.Citizen.Email == AppFactory.CitizenEmail && i.InstitutionId != null).OrderBy(i => i.Id).FirstAsync());
        await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == AppFactory.InstitutionEmail);
            db.IncidentHistories.Add(new IncidentHistory { IncidentId = incident.Id, Type = HistoryType.StatusChanged, OldStatus = incident.Status, NewStatus = incident.Status, UserId = user.Id, Note = NoteMarker + "private-note" });
            await db.SaveChangesAsync();
        });
        using var owner = await CitizenAsync();

        var publicHtml = await BodyAsync(await factory.CreateBrowser().GetAsync($"/Explore/Details/{incident.Id}"));
        var ownHtml = await BodyAsync(await owner.GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain(NoteMarker + "private-note", publicHtml);
        Assert.Contains(NoteMarker + "private-note", ownHtml);
    }

    [Fact]
    public async Task A_closed_incident_shows_a_locked_support_button()
    {
        var id = await AddIncidentAsync(IncidentStatus.Solved, true);

        var html = await BodyAsync(await factory.CreateBrowser().GetAsync($"/Explore/Details/{id}"));

        var button = Regex.Match(html, "<button[^>]*id=\"supBtn\".*?</button>", RegexOptions.Singleline).Value;
        Assert.Contains("disabled", button);
        Assert.Contains("bi-lock-fill", button);
        Assert.Contains("Çözümü paylaş", html);   // the celebration block of a solved incident
    }

    [Fact]
    public async Task The_support_count_on_the_public_page_is_the_real_number()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && OpenStatuses.Contains(i.Status) && i.Citizen.Email == AppFactory.CitizenEmail && i.Supports.Count > 0).OrderBy(i => i.Id).FirstAsync());
        var count = await factory.WithDbAsync(db => db.Supports.CountAsync(s => s.IncidentId == incident.Id));

        var detail = await BodyAsync(await factory.CreateBrowser().GetAsync($"/Explore/Details/{incident.Id}"));

        Assert.Contains($"<span class=\"support-count\">{count}</span>", detail);
        Assert.Contains($"aria-label=\"Destekle: {count}\"", detail);
    }

    // ---------------- share (own page) ----------------

    [Fact]
    public async Task The_own_page_of_a_public_solved_incident_can_share_the_public_link_and_a_private_one_cannot()
    {
        var publicId = await AddIncidentAsync(IncidentStatus.Solved, true);
        var privateId = await AddIncidentAsync(IncidentStatus.Solved, false);
        using var owner = await CitizenAsync();

        var publicHtml = await BodyAsync(await owner.GetAsync($"/Incidents/Details/{publicId}"));
        var privateHtml = await BodyAsync(await owner.GetAsync($"/Incidents/Details/{privateId}"));

        Assert.Contains("data-share", publicHtml);
        Assert.Contains($"data-share-url=\"http://localhost/Explore/Details/{publicId}\"", publicHtml);
        Assert.DoesNotContain("data-share", privateHtml);
    }

    // ---------------- similar incidents ----------------

    [Fact]
    public async Task The_public_page_ends_with_the_four_nearest_public_incidents_of_the_same_category()
    {
        var category = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).Select(c => c.Id).FirstAsync());
        var otherCategory = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).Skip(1).Select(c => c.Id).FirstAsync());
        // a corner of the map where the sample data has no incidents: the distances below are the only ones that count
        const double lat = 39.30, lng = 29.00;
        var target = await AddIncidentAsync(IncidentStatus.New, true, categoryId: category, latitude: lat, longitude: lng);
        var near = new List<int>();
        for (var step = 6; step >= 1; step--) near.Add(await AddIncidentAsync(step % 2 == 0 ? IncidentStatus.Solved : IncidentStatus.InProgress, true, categoryId: category, latitude: lat + step * 0.01, longitude: lng));
        near.Reverse();   // nearest first
        var privateId = await AddIncidentAsync(IncidentStatus.New, false, categoryId: category, latitude: lat + 0.001, longitude: lng);
        var rejectedId = await AddIncidentAsync(IncidentStatus.Rejected, true, categoryId: category, latitude: lat + 0.002, longitude: lng);
        var otherId = await AddIncidentAsync(IncidentStatus.New, true, categoryId: otherCategory, latitude: lat + 0.003, longitude: lng);

        var html = await BodyAsync(await factory.CreateBrowser().GetAsync($"/Explore/Details/{target}"));

        var section = html[html.IndexOf("id=\"similar\"", StringComparison.Ordinal)..];
        Assert.Contains("Benzer sorunlar", section);
        Assert.Equal(near.Take(ExploreService.SimilarCount).ToList(), CardIds(section));   // the nearest four, nearest first
        var all = CardIds(html);
        Assert.DoesNotContain(target, all);      // not the incident itself
        Assert.DoesNotContain(privateId, all);   // never a private one
        Assert.DoesNotContain(rejectedId, all);  // nor a rejected one
        Assert.DoesNotContain(otherId, all);     // nor another category
        Assert.True(html.IndexOf("id=\"similar\"", StringComparison.Ordinal) > html.IndexOf("data-dpanel=\"history\"", StringComparison.Ordinal), "the section is at the bottom");
    }

    [Fact]
    public async Task Without_similar_incidents_the_section_is_not_shown_and_the_own_page_never_has_it()
    {
        var categoryId = await factory.WithDbAsync(async db =>
        {
            var category = new Category { NameTr = "Test Kategori", NameEn = "Test Category", Icon = "bi-three-dots", ColorKey = "blue", SortOrder = 999 };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            return category.Id;
        });
        _categories.Add(categoryId);
        var lonely = await AddIncidentAsync(IncidentStatus.New, true, categoryId: categoryId);
        using var owner = await CitizenAsync();

        var publicHtml = await BodyAsync(await factory.CreateBrowser().GetAsync($"/Explore/Details/{lonely}"));
        var ownHtml = await BodyAsync(await owner.GetAsync($"/Incidents/Details/{lonely}"));

        Assert.DoesNotContain("id=\"similar\"", publicHtml);
        Assert.DoesNotContain("Benzer sorunlar", publicHtml);
        Assert.DoesNotContain("id=\"similar\"", ownHtml);
    }

    // ---------------- landing page ----------------

    [Fact]
    public async Task The_landing_page_lists_the_three_most_recently_solved_public_incidents()
    {
        var expected = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && i.Status == IncidentStatus.Solved)
            .OrderByDescending(i => i.SolvedAt).ThenByDescending(i => i.Id).Select(i => i.Id).Take(3).ToListAsync());

        var html = await BodyAsync(await factory.CreateBrowser().GetAsync("/"));

        Assert.Equal(expected, CardIds(html));
        Assert.Contains("Son çözülen sorunlar", html);
        Assert.Contains("href=\"/Explore?tab=solved\"", html);
    }

    [Fact]
    public async Task The_filter_row_has_the_tabs_next_to_the_view_switch_and_the_map_has_the_density_switch_at_its_end()
    {
        var map = await BodyAsync(await factory.CreateBrowser().GetAsync("/Explore/Map"));
        var view = map.IndexOf("id=\"exView\"", StringComparison.Ordinal);
        var tab = map.IndexOf("id=\"exTab\"", StringComparison.Ordinal);
        Assert.True(view > 0 && tab > view && tab < map.IndexOf("id=\"exCity\"", StringComparison.Ordinal), "the active/solved tabs sit right of the feed/map switch");
        Assert.True(map.IndexOf("data-map-mode=\"heat\"", StringComparison.Ordinal) > map.IndexOf("id=\"exCat\"", StringComparison.Ordinal), "the pins/density switch is at the end of the row");
        Assert.Contains("/lib/leaflet-heat/leaflet-heat.js", map);
        Assert.Contains("data-heat-legend", map);
        Assert.DoesNotContain("data-map-mode", await FeedAsync());   // the feed has no map switch
    }
}
