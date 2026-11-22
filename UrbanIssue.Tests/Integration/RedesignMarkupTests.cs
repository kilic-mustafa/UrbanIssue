using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

/// <summary>Design update v2 (PROJECT_PLAN 8.0): the landing page hero, the panel shell and the status counter tiles.</summary>
[Collection(IntegrationCollection.Name)]
public class RedesignMarkupTests(AppFactory factory)
{
    [Fact]
    public async Task The_landing_page_shows_the_hero_card_and_the_numbered_step_cards()
    {
        var html = await (await factory.CreateBrowser().GetAsync("/")).Content.ReadAsStringAsync();

        Assert.Contains("class=\"hero-card\"", html);
        Assert.Contains("badge-pill st-InProgress", html);
        Assert.Contains("Yol çukuru", html);
        Assert.Contains("chip-routed", html);
        Assert.Contains("chip-status", html);
        Assert.DoesNotContain("phone-screen", html);
        foreach (var tone in new[] { "blue", "sun", "mint" })
        {
            Assert.Contains($"class=\"step-card step-{tone}\"", html);
        }
        Assert.Contains("<span class=\"num\">01</span>", html);
        Assert.Contains("<span class=\"num\">03</span>", html);
    }

    [Fact]
    public async Task The_landing_page_hero_card_is_translated()
    {
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/" });

        var html = await (await client.GetAsync("/")).Content.ReadAsStringAsync();

        Assert.Contains("class=\"hero-card\"", html);
        Assert.Contains("Pothole", html);
        Assert.Contains("Deep pothole in the middle of the road", html);
        Assert.DoesNotContain("Yol çukuru", html);
    }

    [Fact]
    public async Task The_institution_panel_has_a_dark_side_menu_with_the_institution_and_a_light_top_bar()
    {
        var institutionName = await factory.WithDbAsync(db => db.Institutions
            .Where(i => db.Users.Any(u => u.Email == AppFactory.InstitutionEmail && u.InstitutionId == i.Id))
            .Select(i => i.Name).SingleAsync());
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var html = await (await client.GetAsync("/Institution")).Content.ReadAsStringAsync();

        var sideStart = html.IndexOf("<aside class=\"panel-side\"", StringComparison.Ordinal);
        var sideEnd = html.IndexOf("</aside>", sideStart, StringComparison.Ordinal);
        var side = html[sideStart..sideEnd];
        Assert.Contains("class=\"brand\"", side);               // the logo moved into the side menu
        Assert.Contains("side-ctx", side);
        Assert.Contains(institutionName, side);                  // institution context sits under the logo
        Assert.Contains("side-link active", side);
        Assert.DoesNotContain("this.remove();this.parentNode", html); // a missing logo file falls back to the initials (the handler used to throw)

        var topStart = html.IndexOf("<header class=\"panel-top\"", StringComparison.Ordinal);
        var top = html[topStart..html.IndexOf("</header>", topStart, StringComparison.Ordinal)];
        Assert.Contains("data-action=\"side\"", top);            // menu button for small screens
        Assert.Contains("lang-switch", top);
        Assert.Contains("class=\"bell", top);
        Assert.DoesNotContain("text-white", top);                // light bar: the account name must stay readable
        Assert.True(sideStart < topStart, "the side menu comes before the top bar so it spans the full height");
    }

    [Fact]
    public async Task The_language_switch_of_the_panels_posts_to_the_root_home_controller()
    {
        using var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);

        foreach (var (client, page) in new[] { (institution, "/Institution"), (admin, "/Admin") })
        {
            var html = await (await client.GetAsync(page)).Content.ReadAsStringAsync();
            Assert.Contains("class=\"lang-switch\"", html);
            Assert.Contains("action=\"/Home/SetLanguage\"", html);          // not /Institution/Home/SetLanguage or /Admin/Home/SetLanguage
            Assert.DoesNotContain("/Home/SetLanguage\"", html.Replace("action=\"/Home/SetLanguage\"", string.Empty));
        }
    }

    [Fact]
    public async Task The_status_counters_of_both_dashboards_are_tiles_with_an_icon_a_number_and_a_label()
    {
        using var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var institutionHtml = await (await institution.GetAsync("/Institution")).Content.ReadAsStringAsync();
        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        var adminHtml = await (await admin.GetAsync("/Admin")).Content.ReadAsStringAsync();

        foreach (var html in new[] { institutionHtml, adminHtml })
        {
            Assert.Equal(5, CountOf(html, "class=\"stat-tile tone-"));
            foreach (var tone in new[] { "blue", "violet", "sun", "mint", "coral" })
            {
                Assert.Contains($"class=\"stat-tile tone-{tone} ui-card-hover\"", html);
            }
            Assert.Contains("<span class=\"ico\">", html);
        }
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }
        return count;
    }
}
