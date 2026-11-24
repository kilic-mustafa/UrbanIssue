using System.Net;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

/// <summary>The pins / density switch of the two panel maps, and the English version of every admin and institution page.</summary>
[Collection(IntegrationCollection.Name)]
public partial class PanelEnglishAndHeatMapTests(AppFactory factory)
{
    [System.Text.RegularExpressions.GeneratedRegex(@"\s*([<>])\s*")]
    private static partial System.Text.RegularExpressions.Regex WhitespaceBetweenTags();

    // ---------------- Density (heat) map ----------------

    [Theory]
    [InlineData(true, "/Admin/Incidents/Map")]
    [InlineData(false, "/Institution/Incidents/Map")]
    public async Task Both_panel_maps_offer_the_pins_and_density_switch(bool admin, string url)
    {
        using var client = admin
            ? await AdminHttp.AdminAsync(factory)
            : await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var html = await AdminHttp.TextAsync(await client.GetAsync(url));

        Assert.Contains("data-map-mode=\"pins\"", html);
        Assert.True(html.IndexOf("data-map-mode=\"pins\"", StringComparison.Ordinal) < html.IndexOf("data-incident-map", StringComparison.Ordinal), "the switch sits in the filter row above the map");
        Assert.True(html.IndexOf("data-heat-legend", StringComparison.Ordinal) > html.IndexOf("data-incident-map", StringComparison.Ordinal), "the density legend sits under the map");
        Assert.Contains("data-map-mode=\"heat\"", html);
        Assert.Contains("İşaretçiler", html);
        Assert.Contains("Yoğunluk", html);
        Assert.Matches("data-heat-legend[^>]* hidden>", html); // the density legend starts hidden; the status legend belongs to the pins
        Assert.Contains("data-pin-legend", html);
        Assert.Contains("/lib/leaflet-heat/leaflet-heat.js", html);
        Assert.True(html.IndexOf("leaflet.js", StringComparison.Ordinal) < html.IndexOf("leaflet-heat.js", StringComparison.Ordinal)); // the plugin needs Leaflet first
    }

    [Fact]
    public async Task The_heat_plugin_is_served_locally_and_the_panel_script_uses_it()
    {
        var client = factory.CreateBrowser();

        var plugin = await client.GetAsync("/lib/leaflet-heat/leaflet-heat.js");
        Assert.Equal(HttpStatusCode.OK, plugin.StatusCode);
        Assert.Contains("heatLayer", await plugin.Content.ReadAsStringAsync());

        var script = await (await client.GetAsync("/js/panel.js")).Content.ReadAsStringAsync();
        Assert.Contains("L.heatLayer", script);
        Assert.Contains("data-map-mode", script);
    }

    [Fact]
    public async Task The_other_pages_do_not_load_the_heat_plugin()
    {
        using var admin = await AdminHttp.AdminAsync(factory);

        foreach (var url in new[] { "/Admin", "/Admin/Incidents", "/Admin/Incidents/Details/" + await FirstIncidentIdAsync() })
        {
            Assert.DoesNotContain("leaflet-heat", await AdminHttp.TextAsync(await admin.GetAsync(url)));
        }
    }

    // ---------------- English ----------------

    private Task<int> FirstIncidentIdAsync() => factory.WithDbAsync(db => db.Incidents.OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());

    private Task<int> FirstInstitutionIncidentIdAsync()
        => factory.WithDbAsync(db => db.Incidents.Where(i => i.Institution!.Name == "Manisa Büyükşehir Belediyesi").OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());

    private static Dictionary<string, string> Load(string language)
    {
        var path = Path.Combine(TestDatabase.RepoRoot, "UrbanIssue.Web", "Resources", $"SharedResource.{language}.resx");
        return XDocument.Load(path).Root!.Elements("data").ToDictionary(e => (string)e.Attribute("name")!, e => (string?)e.Element("value") ?? string.Empty);
    }

    /// <summary>Turkish interface texts that differ from the English ones: none of them may show on a page in English.</summary>
    private static List<string> TurkishOnlyTexts()
    {
        var tr = Load("tr");
        var en = Load("en");
        return tr.Where(p => en.TryGetValue(p.Key, out var english) && english != p.Value && p.Value.Length >= 8 && !p.Value.Contains('{'))
            .Select(p => p.Value).Where(v => !en.Values.Any(e => e.Contains(v, StringComparison.Ordinal))).ToList();
    }

    private async Task AssertEnglishAsync(HttpClient client, string startPage, IEnumerable<string> urls, string email)
    {
        try
        {
            // The language switch also saves the preferred language of the signed-in user (restored below)
            await HttpHelpers.PostFormAsync(client, startPage, "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = startPage });
            var turkish = TurkishOnlyTexts();
            Assert.True(turkish.Count > 200, "the list of Turkish texts to look for is unexpectedly short");

            foreach (var url in urls)
            {
                var response = await client.GetAsync(url);
                var html = await AdminHttp.TextAsync(response);

                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} answered {(int)response.StatusCode}");
                Assert.Contains("<html lang=\"en\"", html);
                // a text counts when it is a whole element text or a whole attribute value, so names in the data that merely contain a word do not count
                var compact = WhitespaceBetweenTags().Replace(html, "$1");
                var leftovers = turkish.Where(t => compact.Contains(">" + t + "<", StringComparison.Ordinal) || compact.Contains("\"" + t + "\"", StringComparison.Ordinal)).ToList();
                Assert.True(leftovers.Count == 0, $"{url} shows Turkish interface text in English: {string.Join(" | ", leftovers)}");
            }
        }
        finally
        {
            await factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredLanguage, "tr")));
        }
    }

    [Fact]
    public async Task Every_admin_page_is_available_in_english()
    {
        var incident = await FirstIncidentIdAsync();
        var citizen = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync());
        var message = await factory.WithDbAsync(db => db.ContactMessages.OrderBy(m => m.Id).Select(m => m.Id).FirstAsync());
        using var client = await AdminHttp.AdminAsync(factory);

        await AssertEnglishAsync(client, "/Admin", new[]
        {
            "/Admin", "/Admin/Incidents", "/Admin/Incidents?tab=unassigned", "/Admin/Incidents/Map", $"/Admin/Incidents/Details/{incident}",
            "/Admin/Institutions", "/Admin/Institutions/Create", "/Admin/InstitutionUsers", "/Admin/InstitutionUsers/Create",
            "/Admin/Categories", "/Admin/Categories/Create", "/Admin/RoutingRules", "/Admin/RoutingRules/Create",
            "/Admin/Citizens", $"/Admin/Citizens/Details/{citizen}", $"/Admin/Citizens/ResetPassword/{citizen}",
            "/Admin/ContactMessages", $"/Admin/ContactMessages/Details/{message}"
        }, AppFactory.AdminEmail);
    }

    [Fact]
    public async Task Every_institution_page_is_available_in_english()
    {
        var incident = await FirstInstitutionIncidentIdAsync();
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        await AssertEnglishAsync(client, "/Institution", new[]
        {
            "/Institution", "/Institution/Incidents", "/Institution/Incidents/Map", $"/Institution/Incidents/Details/{incident}"
        }, AppFactory.InstitutionEmail);
    }

    [Fact]
    public async Task The_density_switch_is_in_english_too()
    {
        using var client = await AdminHttp.AdminAsync(factory);
        try
        {
            await HttpHelpers.PostFormAsync(client, "/Admin", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/Admin" });

            var html = await AdminHttp.TextAsync(await client.GetAsync("/Admin/Incidents/Map"));

            Assert.Contains("Pins", html);
            Assert.Contains("Density", html);
            Assert.Contains("Map view", html);
            Assert.Contains("The darker the colour", html);
            Assert.DoesNotContain("Yoğunluk", html);
        }
        finally
        {
            await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.AdminEmail).ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredLanguage, "tr")));
        }
    }
}
