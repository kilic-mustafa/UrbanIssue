using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Controllers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>"Sorunlar" and the incident details of the owner (PROJECT_PLAN 7.1, 8.3, 6.7). Incidents added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class MyIncidentsTests(AppFactory factory) : IAsyncLifetime
{
    private const string MertEmail = "mert@example.com";

    private readonly List<int> _created = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_created.Count == 0) return;
        await factory.WithDbAsync(async db =>
        {
            db.Incidents.RemoveRange(await db.Incidents.Where(i => _created.Contains(i.Id)).ToListAsync());
            await db.SaveChangesAsync();
        });
    }

    // ---------------- helpers ----------------

    private Task<HttpClient> CitizenAsync(string email = AppFactory.CitizenEmail) => HttpHelpers.SignedInClientAsync(factory, email, AppFactory.DemoPassword);

    private static int RowCount(string html) => Regex.Matches(html, "class=\"issue-row").Count;

    private static async Task<string> BodyAsync(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    private Task<List<Incident>> IncidentsOfAsync(string email) => factory.WithDbAsync(db => db.Incidents.AsNoTracking().Where(i => i.Citizen.Email == email).ToListAsync());

    /// <summary>Adds old incidents for the citizen so that the list needs a second page.</summary>
    private async Task AddIncidentsAsync(string email, int count)
    {
        await factory.WithDbAsync(async db =>
        {
            var owner = await db.Users.SingleAsync(u => u.Email == email);
            var category = await db.Categories.OrderBy(c => c.SortOrder).FirstAsync();
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            var added = Enumerable.Range(1, count).Select(k => new Incident
            {
                CitizenId = owner.Id, CategoryId = category.Id, CityId = district.CityId, DistrictId = district.Id,
                Description = $"paging test {k}", Address = "x", Latitude = 38.45, Longitude = 27.95,
                CreatedAt = DateTime.UtcNow.AddDays(-200 - k), UpdatedAt = DateTime.UtcNow.AddDays(-200 - k)
            }).ToList();
            db.Incidents.AddRange(added);
            await db.SaveChangesAsync();
            _created.AddRange(added.Select(i => i.Id));
        });
    }

    // ---------------- the list ----------------

    [Fact]
    public async Task The_list_shows_only_the_incidents_of_the_signed_in_citizen_with_their_counts()
    {
        var elif = await IncidentsOfAsync(AppFactory.CitizenEmail);
        var mert = await IncidentsOfAsync(MertEmail);
        var client = await CitizenAsync();

        var html = await BodyAsync(await client.GetAsync("/Incidents"));

        Assert.Equal(Math.Min(elif.Count, IncidentsController.PageSize), RowCount(html));
        foreach (var incident in elif.Take(IncidentsController.PageSize).Where(i => i.CreatedAt > DateTime.UtcNow.AddDays(-100))) Assert.Contains($"/Incidents/Details/{incident.Id}\"", html);
        foreach (var incident in mert) Assert.DoesNotContain($"/Incidents/Details/{incident.Id}\"", html);
        Assert.Matches($"""class="n">{elif.Count}</span>""", html); // "all" count
        Assert.Contains("hâlâ açık", html);                          // the lead sentence
    }

    [Fact]
    public async Task The_status_filter_lists_only_that_status()
    {
        var elif = await IncidentsOfAsync(AppFactory.CitizenEmail);
        var solved = elif.Where(i => i.Status == IncidentStatus.Solved).ToList();
        Assert.NotEmpty(solved);
        var client = await CitizenAsync();

        var html = await BodyAsync(await client.GetAsync("/Incidents?status=Solved"));

        Assert.Equal(solved.Count, RowCount(html));
        foreach (var incident in elif.Where(i => i.Status != IncidentStatus.Solved)) Assert.DoesNotContain($"/Incidents/Details/{incident.Id}\"", html);
        Assert.Contains("class=\"active\"", html);
    }

    [Theory]
    [InlineData("/Incidents?status=bogus")]
    [InlineData("/Incidents?status=99")]
    [InlineData("/Incidents?status=1")]  // a number is not a status name
    [InlineData("/Incidents?page=-3")]
    [InlineData("/Incidents?page=999")]
    [InlineData("/Incidents?page=abc")]
    public async Task Odd_query_values_never_break_the_list(string url)
    {
        var response = await (await CitizenAsync()).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_status_without_incidents_shows_the_filter_empty_state_without_a_report_button()
    {
        var elif = await IncidentsOfAsync(AppFactory.CitizenEmail);
        Assert.DoesNotContain(elif, i => i.Status == IncidentStatus.Rejected);

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync("/Incidents?status=Rejected"));

        Assert.Equal(0, RowCount(html));
        Assert.Contains("Bu durumda sorun yok", html);
        Assert.DoesNotContain("bi-camera-fill", html[html.IndexOf("<main", StringComparison.Ordinal)..]); // only the empty state of an empty list has the "report" button (the navbar has its own)
    }

    [Fact]
    public async Task A_new_citizen_sees_the_empty_state_with_a_button_to_report()
    {
        var email = $"empty-{Guid.NewGuid():N}@example.com";
        using var client = factory.CreateBrowser();
        var register = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Boş Liste", ["Email"] = email, ["Password"] = "Pass1234a", ["ConfirmPassword"] = "Pass1234a", ["AcceptKvkk"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, register.StatusCode);

        var html = await BodyAsync(await client.GetAsync("/Incidents"));

        Assert.Equal(0, RowCount(html));
        Assert.Contains("Henüz bir sorun bildirmediniz", html);
        Assert.Contains("bi-camera-fill", html);
        Assert.DoesNotContain("Merhaba", html);   // no greeting above the title
    }

    [Fact]
    public async Task A_long_list_is_split_into_pages_with_working_links()
    {
        await AddIncidentsAsync(AppFactory.CitizenEmail, 8);
        var total = (await IncidentsOfAsync(AppFactory.CitizenEmail)).Count;
        Assert.True(total > IncidentsController.PageSize);
        var client = await CitizenAsync();

        var first = await BodyAsync(await client.GetAsync("/Incidents"));
        var second = await BodyAsync(await client.GetAsync("/Incidents?page=2"));
        var beyond = await BodyAsync(await client.GetAsync("/Incidents?page=99"));

        Assert.Equal(IncidentsController.PageSize, RowCount(first));
        Assert.Contains("rel=\"next\"", first);
        Assert.DoesNotContain("rel=\"prev\"", first);
        Assert.Equal(total - IncidentsController.PageSize, RowCount(second));
        Assert.Contains("rel=\"prev\"", second);
        Assert.DoesNotContain("rel=\"next\"", second);
        Assert.Equal(RowCount(second), RowCount(beyond)); // a page past the end shows the last page
        Assert.Contains($"{total} kayıttan 11–{total} arası", second);
    }

    [Fact]
    public async Task Only_citizens_can_open_the_list()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().GetAsync("/Incidents")).StatusCode);
        var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(await institution.GetAsync("/Incidents")));
    }

    // ---------------- the details ----------------

    [Fact]
    public async Task The_owner_sees_the_details_with_header_map_summary_institution_and_timeline()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Institution).Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.Status == IncidentStatus.InProgress && i.InstitutionId != null)
            .OrderBy(i => i.Id).FirstAsync());
        var client = await CitizenAsync();

        var response = await client.GetAsync($"/Incidents/Details/{incident.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await BodyAsync(response);
        Assert.Contains($"#{incident.Id}", html);
        Assert.Contains("class=\"ba-header\"", html);
        Assert.Contains("Çözüm fotoğrafı bekleniyor", html);      // no "after" photo yet
        Assert.Contains("id=\"dMap\"", html);
        var text = WebUtility.HtmlDecode(html); // the page encodes quotes and apostrophes
        Assert.Contains(incident.Address, text);
        Assert.Contains(incident.Description, text);
        Assert.Contains(incident.Institution!.Name, text);
        Assert.Contains("Sorun bildirildi", html);                 // the first timeline entry
        Assert.Contains("id=\"viewerModal\"", html);
        Assert.Contains("/js/incident-detail.js", html);
    }

    [Fact]
    public async Task The_details_show_the_info_line_above_the_photos_then_the_message_button_and_four_tabs()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Institution).Include(i => i.Category)
            .Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.IsPublic && i.InstitutionId != null && i.Status == IncidentStatus.InProgress).OrderBy(i => i.Id).FirstAsync());

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        // the photos side by side (both labels) come first, nothing above them; then the tabs, then the buttons at the end
        var photos = html.IndexOf("class=\"ba-header\"", StringComparison.Ordinal);
        var actions = html.IndexOf("class=\"detail-stack\"", StringComparison.Ordinal);
        var tabs = html.IndexOf("class=\"seg detail-tabs\"", StringComparison.Ordinal);
        Assert.True(photos >= 0 && photos < tabs && tabs < actions, "order of the page");
        Assert.DoesNotContain("detail-line", html);                          // no info line above the photos any more
        Assert.DoesNotContain("Sorun no:", html);
        Assert.Contains("class=\"ba-label\">Önce", html[photos..tabs]);
        Assert.Contains("class=\"ba-label\">Sonra", html[photos..tabs]);
        Assert.DoesNotContain("detail-head", html);
        Assert.DoesNotContain("ba-switch", html);
        // plain buttons at the end of the body (not sticky): message the institution, then view in Explore under it
        Assert.DoesNotContain("detail-bar", html);
        var message = html.IndexOf($"href=\"/Messages/Thread/{incident.Id}\"", actions, StringComparison.Ordinal);
        var explore = html.IndexOf($"href=\"/Explore/Details/{incident.Id}\"", actions, StringComparison.Ordinal);
        Assert.True(message > 0 && message < explore, "message button first, view-in-Explore under it");
        Assert.Contains("Kuruma mesaj gönder", html[actions..]);
        Assert.DoesNotContain("support-btn", html);
        Assert.DoesNotContain("data-vote=", html);   // nothing to click: the count is information only

        foreach (var key in new[] { "overview", "comments", "history" })
        {
            Assert.Contains($"data-dtab=\"{key}\"", html);
            Assert.Contains($"data-dpanel=\"{key}\"", html);
        }
        Assert.DoesNotContain("data-dtab=\"location\"", html);
        var overview = WebUtility.HtmlDecode(html[html.IndexOf("data-dpanel=\"overview\"", StringComparison.Ordinal)..html.IndexOf("data-dpanel=\"comments\"", StringComparison.Ordinal)]);
        Assert.Contains("Detaylı bakış", html[tabs..]);
        Assert.Contains("id=\"dMap\"", overview);
        Assert.Contains(incident.Address, overview);
        Assert.Contains(incident.Category.NameTr, overview);
        Assert.Contains(incident.Institution!.Name, overview);
        Assert.True(overview.IndexOf(incident.Description, StringComparison.Ordinal) < overview.IndexOf("id=\"dMap\"", StringComparison.Ordinal), "description before the map");
        var reporterAt = overview.IndexOf("Elif Y.", StringComparison.Ordinal);
        Assert.True(reporterAt < overview.IndexOf(incident.Institution!.Name, StringComparison.Ordinal), "the reporter is above the responsible institution");
        Assert.True(overview.IndexOf(incident.Category.NameTr, StringComparison.Ordinal) < reporterAt, "category, then reporter, then institution");
        // the last row of the tab: the visibility (here: public)
        var visibility = overview.IndexOf("Görünürlük", StringComparison.Ordinal);
        Assert.True(visibility > overview.IndexOf(incident.Institution!.Name, StringComparison.Ordinal), "visibility is the last row");
        Assert.Contains("Herkese açık", overview[visibility..]);
        Assert.DoesNotContain("Yalnızca siz, atanan kurum", overview);
        Assert.Contains("Durum geçmişi", html[tabs..]);
        Assert.Contains("/js/detail-tabs.js", html);
        Assert.DoesNotContain("id=\"msgForm\"", html);          // messaging lives on its own page
        Assert.DoesNotContain("data-share", html);
        Assert.DoesNotContain("container-narrow", html);   // the same width as the navbar
    }

    [Fact]
    public async Task A_solved_incident_shows_the_after_photo_and_a_rejected_one_the_placeholder()
    {
        var solved = await AddIncidentWithPhotosAsync(1, 1);
        await factory.WithDbAsync(async db => { var i = await db.Incidents.FindAsync(solved); i!.Status = IncidentStatus.Solved; await db.SaveChangesAsync(); });
        var rejected = await AddIncidentWithPhotosAsync(1, 0);
        await factory.WithDbAsync(async db => { var i = await db.Incidents.FindAsync(rejected); i!.Status = IncidentStatus.Rejected; await db.SaveChangesAsync(); });
        var client = await CitizenAsync();

        var solvedHtml = await BodyAsync(await client.GetAsync($"/Incidents/Details/{solved}"));
        var rejectedHtml = await BodyAsync(await client.GetAsync($"/Incidents/Details/{rejected}"));

        Assert.DoesNotContain("Çözüm fotoğrafı bekleniyor", solvedHtml);
        Assert.Contains("data-share", solvedHtml);   // the celebration block of a solved incident
        Assert.DoesNotContain("data-share", rejectedHtml);
        Assert.Contains("Çözüm fotoğrafı bekleniyor", rejectedHtml);
    }

    [Fact]
    public async Task The_message_button_needs_an_institution_and_an_open_incident_or_a_conversation()
    {
        var noInstitution = await AddIncidentWithPhotosAsync(1, 0);   // still in the admin queue
        var solved = await AddIncidentWithPhotosAsync(1, 1);
        await factory.WithDbAsync(async db =>
        {
            var i = await db.Incidents.FindAsync(solved);
            i!.Status = IncidentStatus.Solved;
            i.InstitutionId = (await db.Institutions.OrderBy(x => x.Id).FirstAsync()).Id;
            await db.SaveChangesAsync();
        });
        var client = await CitizenAsync();

        Assert.DoesNotContain("Kuruma mesaj gönder", await BodyAsync(await client.GetAsync($"/Incidents/Details/{noInstitution}")));
        Assert.DoesNotContain("Kuruma mesaj gönder", await BodyAsync(await client.GetAsync($"/Incidents/Details/{solved}")));   // closed, nothing to read
    }

    [Fact]
    public async Task A_private_incident_has_no_comments_section()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Where(i => i.Citizen.Email == AppFactory.CitizenEmail && !i.IsPublic).OrderBy(i => i.Id).FirstAsync());

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("data-dtab=\"comments\"", html);
        Assert.DoesNotContain("data-dpanel=\"comments\"", html);
        Assert.Contains("data-dtab=\"history\"", html);
    }

    [Fact]
    public async Task The_details_never_show_the_road_class()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.RoadClass != null).FirstAsync());
        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("RoadClass", html);
        Assert.DoesNotContain("Yol türü", html);
    }

    [Fact]
    public async Task A_solved_incident_shows_the_before_and_after_photos_in_the_viewer()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Photos)
            .Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.Status == IncidentStatus.Solved && i.Photos.Any(p => p.Type == PhotoType.After)).FirstAsync());
        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("Çözüm fotoğrafı bekleniyor", html);
        var json = Regex.Match(html, "<script type=\"application/json\" id=\"viewer-data\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        using var photos = JsonDocument.Parse(System.Net.WebUtility.HtmlDecode(json));
        var labels = photos.RootElement.EnumerateArray().Select(p => p.GetProperty("label").GetString()).ToList();
        Assert.Equal(incident.Photos.Count, labels.Count);
        Assert.Equal("Sonra", labels[^1]);   // after photos come last
        Assert.Equal("Önce", labels[0]);
        Assert.Equal(labels.Count(l => l == "Önce"), incident.Photos.Count(p => p.Type == PhotoType.Before));
        Assert.Contains($"data-viewer-index=\"{labels.Count(l => l == "Önce")}\"", html); // the "after" panel opens the first after photo
    }

    private async Task<int> AddIncidentWithPhotosAsync(int before, int after)
    {
        var id = await factory.WithDbAsync(async db =>
        {
            var owner = await db.Users.SingleAsync(u => u.Email == AppFactory.CitizenEmail);
            var category = await db.Categories.OrderBy(c => c.SortOrder).FirstAsync();
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            var photos = Enumerable.Range(1, before).Select(i => new IncidentPhoto { FilePath = $"uploads/test/b{i}.jpg", Type = PhotoType.Before })
                .Concat(Enumerable.Range(1, after).Select(i => new IncidentPhoto { FilePath = $"uploads/test/a{i}.jpg", Type = PhotoType.After })).ToList();
            var incident = new Incident
            {
                CitizenId = owner.Id, CategoryId = category.Id, CityId = district.CityId, DistrictId = district.Id, Description = "photo counter test", Address = "x",
                Latitude = 38.45, Longitude = 27.95, Photos = photos
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            return incident.Id;
        });
        _created.Add(id);
        return id;
    }

    [Theory]
    [InlineData(1, 0, 0, 0)]  // one photo, nothing to count
    [InlineData(2, 0, 1, 0)]  // the counter belongs to the "before" panel, not to the empty "after" placeholder
    [InlineData(3, 1, 1, 0)]
    [InlineData(1, 2, 0, 1)]
    [InlineData(2, 3, 1, 1)]
    public async Task Each_photo_panel_counts_only_its_own_photos(int before, int after, int expectedBeforeCounters, int expectedAfterCounters)
    {
        var id = await AddIncidentWithPhotosAsync(before, after);

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{id}"));

        // the header up to the end of the photo panels; the "after" panel starts at its label ("Sonra")
        var start = html.IndexOf("class=\"ba-header\"", StringComparison.Ordinal);
        var header = html[start..html.IndexOf("class=\"seg detail-tabs\"", start, StringComparison.Ordinal)];
        var split = header.IndexOf("class=\"ba-label\">Sonra", StringComparison.Ordinal);
        Assert.True(split > 0, "the 'after' panel was not found");
        var beforePanel = header[..split];
        var afterPanel = header[split..];

        Assert.Equal(expectedBeforeCounters, Regex.Matches(beforePanel, "class=\"ba-counter\"").Count);
        Assert.Equal(expectedAfterCounters, Regex.Matches(afterPanel, "class=\"ba-counter\"").Count);
        Assert.DoesNotContain("1 / ", header);   // the counter is the icon only
    }

    [Fact]
    public async Task A_private_incident_is_visible_to_its_owner_without_public_parts()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Where(i => i.Citizen.Email == AppFactory.CitizenEmail && !i.IsPublic).FirstAsync());
        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("/Explore/Details/", html);   // no link to a public page
        Assert.Contains("Görünürlük", html);
        Assert.Contains("Özel", html[html.IndexOf("Görünürlük", StringComparison.Ordinal)..]);
        Assert.DoesNotContain("Yalnızca siz, atanan kurum", WebUtility.HtmlDecode(html));   // no long explanation under the visibility
        Assert.DoesNotContain("data-share", html);
        var strip = html.IndexOf("class=\"status-strip", StringComparison.Ordinal);
        Assert.True(strip > 0 && strip < html.IndexOf("id=\"baHeader\"", StringComparison.Ordinal), "the status strip sits above the photos");
        Assert.Contains("Son güncelleme", html);
        var tab = html[html.IndexOf("data-dpanel=\"overview\"", StringComparison.Ordinal)..];
        Assert.Contains("bi-lock-fill", tab);
    }

    [Fact]
    public async Task Another_citizens_incident_and_unknown_ids_are_not_found()
    {
        var mertsIncident = (await IncidentsOfAsync(MertEmail)).First(i => i.IsPublic);
        var elif = await CitizenAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/Incidents/Details/{mertsIncident.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync("/Incidents/Details/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync("/Incidents/Details/0")).StatusCode);
    }

    [Fact]
    public async Task Visitors_and_institution_users_cannot_open_the_details()
    {
        var incident = (await IncidentsOfAsync(AppFactory.CitizenEmail)).First();

        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().GetAsync($"/Incidents/Details/{incident.Id}")).StatusCode);
        var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(await institution.GetAsync($"/Incidents/Details/{incident.Id}")));
    }

    [Fact]
    public async Task An_incident_without_an_institution_says_that_it_is_not_assigned_yet()
    {
        var noise = await factory.WithDbAsync(db => db.Categories.Where(c => c.SortOrder == 10).Select(c => c.Id).SingleAsync());
        await factory.WithDbAsync(async db =>
        {
            var owner = await db.Users.SingleAsync(u => u.Email == AppFactory.CitizenEmail);
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            var incident = new Incident
            {
                CitizenId = owner.Id, CategoryId = noise, CityId = district.CityId, DistrictId = district.Id,
                Description = "unassigned details test", Address = "x", Latitude = 38.45, Longitude = 27.95
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            _created.Add(incident.Id);
        });
        var id = _created[^1];

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{id}"));

        Assert.Contains("Henüz atanmadı", html);
    }
}
