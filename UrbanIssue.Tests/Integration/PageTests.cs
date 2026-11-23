using System.Text.RegularExpressions;
using System.Net;
using System.Text.Json;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class PageTests(AppFactory factory)
{
    [Fact]
    public async Task The_landing_page_is_turkish_by_default()
    {
        var html = await (await factory.CreateBrowser().GetAsync("/")).Content.ReadAsStringAsync();

        Assert.Contains("lang=\"tr\"", html);
        Assert.Contains("Şehrindeki sorunlar artık", html);
        Assert.Contains("Keşfet", html);
        Assert.Contains("layout-site", html);
        Assert.DoesNotContain("bottom-nav", html); // the mobile bottom bar is for signed-in citizens only
        foreach (var href in new[] { "/Incidents\"", "/Messages\"", "/Profile\"" }) Assert.DoesNotContain($"href=\"{href}", html); // no citizen buttons for visitors
    }

    [Fact]
    public async Task The_language_switch_changes_the_whole_page_and_is_remembered()
    {
        using var client = factory.CreateBrowser();

        var switched = await HttpHelpers.PostFormAsync(client, "/", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/" });
        Assert.Equal(HttpStatusCode.Redirect, switched.StatusCode);
        Assert.Equal("/", HttpHelpers.RedirectPath(switched));

        var html = await (await client.GetAsync("/")).Content.ReadAsStringAsync();
        Assert.Contains("lang=\"en\"", html);
        Assert.Contains("Explore", html);
        Assert.DoesNotContain("Keşfet", html);

        // another page keeps the language
        var login = await (await client.GetAsync("/Account/Login")).Content.ReadAsStringAsync();
        Assert.Contains("Welcome back", login);
    }

    [Fact]
    public async Task The_language_switch_ignores_unsupported_languages_and_external_return_urls()
    {
        using var client = factory.CreateBrowser();

        var response = await HttpHelpers.PostFormAsync(client, "/", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "de", ["returnUrl"] = "https://evil.example/" });

        Assert.Equal("/", HttpHelpers.RedirectPath(response));
        Assert.Contains("lang=\"tr\"", await (await client.GetAsync("/")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_signed_in_users_language_is_saved_and_applied_at_the_next_sign_in()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        await HttpHelpers.PostFormAsync(client, "/Profile", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/Profile" });

        await factory.WithDbAsync(async db =>
        {
            var user = db.Users.Single(u => u.Email == AppFactory.CitizenEmail);
            Assert.Equal("en", user.PreferredLanguage);
            await Task.CompletedTask;
        });

        using var newBrowser = factory.CreateBrowser(); // no cookie: Turkish, but the sign in applies the preference
        await HttpHelpers.LoginAsync(newBrowser, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        Assert.Contains("lang=\"en\"", await (await newBrowser.GetAsync("/Profile")).Content.ReadAsStringAsync());

        // put it back for the other tests
        await HttpHelpers.PostFormAsync(newBrowser, "/Profile", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "tr", ["returnUrl"] = "/" });
    }

    [Fact]
    public async Task The_navigation_contains_every_link_of_the_citizen_menu()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var html = await (await client.GetAsync("/Profile")).Content.ReadAsStringAsync();

        foreach (var href in new[] { "/Explore", "/Incidents", "/Incidents/Create", "/Notifications", "/Profile", "/Profile/ChangePassword", "/Home/Faq", "/Home/Contact" })
        {
            Assert.Contains($"href=\"{href}\"", html);
        }
    }

    [Fact]
    public async Task The_panel_menus_contain_every_link_of_their_role()
    {
        using var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var institutionHtml = await (await institution.GetAsync("/Institution")).Content.ReadAsStringAsync();
        foreach (var href in new[] { "/Institution", "/Institution/Incidents", "/Institution/Incidents/Map", "/Notifications", "/Profile" })
        {
            Assert.Contains($"href=\"{href}\"", institutionHtml);
        }
        Assert.DoesNotContain("href=\"/Admin", institutionHtml);

        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        var adminHtml = await (await admin.GetAsync("/Admin")).Content.ReadAsStringAsync();
        foreach (var href in new[] { "/Admin", "/Admin/Incidents", "/Admin/Institutions", "/Admin/InstitutionUsers", "/Admin/Citizens", "/Admin/Categories", "/Admin/RoutingRules", "/Admin/ContactMessages" })
        {
            Assert.Contains($"href=\"{href}\"", adminHtml);
        }
    }

    [Fact]
    public async Task The_component_gallery_renders_the_shared_partials_with_sample_data()
    {
        var response = await factory.CreateBrowser().GetAsync("/Dev/Components");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("badge-pill st-New", html);
        Assert.Contains("badge-pill st-Solved", html);
        Assert.Contains("issue-card", html);
        Assert.Contains("class=\"vote", html);
        // a closed (solved / rejected) incident shows a lock and a "closed" hint instead of the arrow
        Assert.Matches("class=\"vote[^\"]*\\bclosed\\b", html);
        Assert.Contains("bi-lock-fill", html);
        Assert.Contains("title=\"Bu sorun kapandı; artık destek verilemez.\"", html);
        Assert.Contains("class=\"timeline\"", html);
        Assert.Contains("inst-logo", html);
        Assert.Contains("uploads/incidents/", html);   // real sample photos
        Assert.Contains("Sorun bildirildi", html);     // first timeline entry
        Assert.Contains("kurumuna iletildi", html);
        Assert.Contains("Başka kuruma aktarıldı", html);
    }

    [Fact]
    public async Task Districts_are_returned_as_json_for_everyone_in_turkish_order()
    {
        var cityId = await factory.WithDbAsync(db => Task.FromResult(db.Cities.Single().Id));
        var response = await factory.CreateBrowser().GetAsync($"/Lookup/Districts?cityId={cityId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var names = json.RootElement.EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();

        Assert.Equal(17, names.Count);
        Assert.Equal("Ahmetli", names[0]);
        Assert.Equal("Yunusemre", names[^1]);
        Assert.True(names.IndexOf("Şehzadeler") < names.IndexOf("Turgutlu")); // Ş sorts after S, before T

        var none = await factory.CreateBrowser().GetAsync("/Lookup/Districts?cityId=999999");
        using var empty = JsonDocument.Parse(await none.Content.ReadAsStringAsync());
        Assert.Equal(0, empty.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task User_input_is_encoded_in_pages()
    {
        using var client = factory.CreateBrowser();
        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "<script>alert(1)</script>",
            ["Email"] = "not-an-email",
            ["Password"] = "short",
            ["ConfirmPassword"] = "other",
            ["AcceptKvkk"] = "false"
        });

        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    // ---------------- phone menu of the site header ----------------

    private static string MobileMenu(string html)
    {
        var start = html.IndexOf("id=\"mobileMenu\"", StringComparison.Ordinal);
        Assert.True(start > 0, "the phone menu is missing");
        return html[start..html.IndexOf("</aside>", start, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task A_visitor_gets_a_hamburger_menu_with_the_public_links_and_the_login_button_in_the_header()
    {
        var html = await (await factory.CreateBrowser().GetAsync("/")).Content.ReadAsStringAsync();

        Assert.Contains("id=\"navToggle\"", html);
        Assert.Contains("aria-controls=\"mobileMenu\"", html);
        var menu = MobileMenu(html);
        foreach (var href in new[] { "/Explore", "/Home/Faq", "/Home/Contact" }) Assert.Contains($"href=\"{href}\"", menu);
        Assert.DoesNotContain("/Incidents", menu);   // own incidents and messages are for citizens
        Assert.DoesNotContain("/Messages", menu);
        Assert.Contains("<span class=\"brand-text\">UrbanIssue</span>", html);   // the name stays on phones too
        // "Log in" is in the header at every width (not hidden on phones any more)
        var header = html[html.IndexOf("id=\"siteNav\"", StringComparison.Ordinal)..html.IndexOf("id=\"mobileMenu\"", StringComparison.Ordinal)];
        var login = Regex.Match(header, "<a [^>]*href=\"/Account/Login\"[^>]*>").Value;
        Assert.NotEmpty(login);
        Assert.DoesNotContain("d-none", login);
        var register = Regex.Match(header, "<a [^>]*href=\"/Account/Register\"[^>]*>").Value;
        Assert.Contains("d-none d-sm-inline-flex", register);   // "Register" is left out of the phone header (it is on the login page and in the menu of the pages)
    }

    [Fact]
    public async Task A_citizen_has_the_hamburger_first_in_the_header_the_drawer_has_only_the_faq_and_contact_and_the_account_menu_has_the_logout()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var html = await (await client.GetAsync("/Explore")).Content.ReadAsStringAsync();

        var header = html[html.IndexOf("<header class=\"site-nav\"", StringComparison.Ordinal)..html.IndexOf("</header>", StringComparison.Ordinal)];
        Assert.True(header.IndexOf("id=\"navToggle\"", StringComparison.Ordinal) < header.IndexOf("class=\"brand\"", StringComparison.Ordinal), "the hamburger is the first element of the header");
        var menu = MobileMenu(html);
        foreach (var href in new[] { "/Home/Faq", "/Home/Contact" }) Assert.Contains($"href=\"{href}\"", menu);
        foreach (var href in new[] { "/Explore", "/Incidents", "/Messages" }) Assert.DoesNotContain($"href=\"{href}\"", menu);   // the bottom bar has these
        var drawer = html[html.IndexOf("id=\"mobileMenu\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain("/Account/Logout", drawer[..drawer.IndexOf("</aside>", StringComparison.Ordinal)]);   // no logout in the hamburger panel
        var account = header[header.IndexOf("dropdown-menu", StringComparison.Ordinal)..];
        Assert.Contains("action=\"/Account/Logout\"", account);   // it is in the avatar menu at the top right
        Assert.DoesNotContain("d-none d-lg-block\"><div class=\"dropdown", header);   // and that menu is visible on phones too
    }

    [Fact]
    public async Task The_footer_has_the_logo_and_the_links_but_no_slogan()
    {
        var html = await (await factory.CreateBrowser().GetAsync("/Home/Faq")).Content.ReadAsStringAsync();

        var footer = html[html.IndexOf("<footer", StringComparison.Ordinal)..html.IndexOf("</footer>", StringComparison.Ordinal)];
        Assert.Contains("class=\"brand\"", footer);
        Assert.Contains("href=\"/Home/Contact\"", footer);
        Assert.DoesNotContain("artık tek yerde", footer);
    }
}
