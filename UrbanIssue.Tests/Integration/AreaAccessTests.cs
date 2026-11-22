using System.Net;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

/// <summary>Who can open which area (PROJECT_PLAN 2 and the Phase 0 acceptance criteria).</summary>
[Collection(IntegrationCollection.Name)]
public class AreaAccessTests(AppFactory factory)
{
    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/Institutions")]
    [InlineData("/Admin/Incidents")]
    [InlineData("/Institution")]
    [InlineData("/Institution/Incidents")]
    [InlineData("/Incidents")]
    [InlineData("/Profile")]
    [InlineData("/Notifications")]
    public async Task Anonymous_visitors_are_sent_to_the_login_page(string url)
    {
        var response = await factory.CreateBrowser().GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(response));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Faq")]
    [InlineData("/Home/Contact")]
    [InlineData("/Explore")]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task Public_pages_are_open_to_visitors(string url)
    {
        var response = await factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/Institutions")]
    [InlineData("/Institution")]
    [InlineData("/Institution/Incidents")]
    public async Task A_citizen_cannot_open_the_panels(string url)
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));

        var denied = await client.GetAsync(HttpHelpers.RedirectPath(response));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task A_citizen_sees_the_citizen_pages()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Incidents")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Incidents/Create")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Profile")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Profile/ChangePassword")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Notifications")).StatusCode);
    }

    [Fact]
    public async Task An_institution_user_sees_the_institution_panel_with_the_institution_name()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var panel = await client.GetAsync("/Institution");
        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        var html = await panel.Content.ReadAsStringAsync();
        Assert.Contains("Manisa Büyükşehir Belediyesi", html);
        Assert.Contains("layout-panel", html);

        // the list is called "Sorunlar" in both panels; the dashboard has no extra "go to requests" button
        Assert.Contains("Sorunlar", html);
        Assert.DoesNotContain("Taleplere git", html);
        Assert.DoesNotContain("btn btn-primary\"><i class=\"bi bi-inboxes", html);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Institution/Incidents")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Institution/Incidents/Map")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Profile")).StatusCode);
    }

    [Fact]
    public async Task The_panel_top_bar_shows_the_institution_logo_and_name_or_the_admin_title()
    {
        // the context area is a view component: its tag must be rendered, not printed as "<vc:panel-context>"
        using var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var institutionHtml = await (await institution.GetAsync("/Institution")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<vc:", institutionHtml);
        // since the design update the context sits at the top of the side menu
        var start = institutionHtml.IndexOf("class=\"side-ctx\"", StringComparison.Ordinal);
        var top = institutionHtml.Substring(start, Math.Min(900, institutionHtml.Length - start));
        Assert.Contains("inst-logo", top);
        Assert.Contains("Manisa Büyükşehir Belediyesi", top);

        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        var adminHtml = await (await admin.GetAsync("/Admin")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<vc:", adminHtml);
        Assert.Contains("Yönetici paneli", adminHtml[adminHtml.IndexOf("class=\"side-ctx\"", StringComparison.Ordinal)..]);
    }

    [Fact]
    public async Task The_issue_list_has_the_same_name_in_the_admin_and_institution_panels()
    {
        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        var adminHtml = await (await admin.GetAsync("/Admin/Incidents")).Content.ReadAsStringAsync();
        Assert.Contains("Sorunlar", adminHtml);
        Assert.DoesNotContain("Talepler", adminHtml);

        using var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var institutionHtml = await (await institution.GetAsync("/Institution/Incidents")).Content.ReadAsStringAsync();
        Assert.Contains("Sorunlar", institutionHtml);
        Assert.DoesNotContain("Talepler", institutionHtml);
    }

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Incidents")]
    public async Task An_institution_user_cannot_open_the_admin_panel_or_citizen_pages(string url)
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task An_admin_sees_the_admin_panel_and_every_admin_page()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);

        foreach (var url in new[]
        {
            "/Admin", "/Admin/Incidents", "/Admin/Institutions", "/Admin/InstitutionUsers", "/Admin/Citizens",
            "/Admin/Categories", "/Admin/RoutingRules", "/Admin/ContactMessages", "/Profile", "/Notifications"
        })
        {
            var response = await client.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}");
        }
    }

    [Theory]
    [InlineData("/Institution")]
    [InlineData("/Incidents")]
    public async Task An_admin_cannot_open_the_institution_panel(string url)
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);

        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
    }

    [Theory]
    [InlineData(AppFactory.CitizenEmail, AppFactory.DemoPassword, "/Incidents")]
    [InlineData(AppFactory.InstitutionEmail, AppFactory.DemoPassword, "/Institution")]
    [InlineData(AppFactory.AdminEmail, AppFactory.AdminPassword, "/Admin")]
    public async Task Login_goes_to_the_home_of_the_role(string email, string password, string expected)
    {
        using var client = factory.CreateBrowser();
        var response = await HttpHelpers.LoginAsync(client, email, password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task Login_honors_a_local_return_url_only()
    {
        using var client = factory.CreateBrowser();
        var local = await HttpHelpers.PostFormAsync(client, "/Account/Login", "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = AppFactory.CitizenEmail, ["Password"] = AppFactory.DemoPassword, ["ReturnUrl"] = "/Profile"
        });
        Assert.Equal("/Profile", HttpHelpers.RedirectPath(local));

        using var other = factory.CreateBrowser();
        var external = await HttpHelpers.PostFormAsync(other, "/Account/Login", "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = AppFactory.CitizenEmail, ["Password"] = AppFactory.DemoPassword, ["ReturnUrl"] = "https://evil.example/phish"
        });
        Assert.Equal("/Incidents", HttpHelpers.RedirectPath(external));
    }

    [Fact]
    public async Task Post_requests_without_an_anti_forgery_token_are_rejected()
    {
        using var client = factory.CreateBrowser();
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = AppFactory.CitizenEmail, ["Password"] = AppFactory.DemoPassword
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_signs_the_user_out()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var logout = await HttpHelpers.PostFormAsync(client, "/Profile", "/Account/Logout", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        var after = await client.GetAsync("/Profile");
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(after));
    }

    [Fact]
    public async Task Unknown_pages_show_the_404_page()
    {
        var response = await factory.CreateBrowser().GetAsync("/this-page-does-not-exist");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Sayfa bulunamadı", html);
    }
}
