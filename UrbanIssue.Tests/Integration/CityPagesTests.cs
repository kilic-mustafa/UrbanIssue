using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class CityPagesTests(AppFactory factory)
{
    private Task<HttpClient> CitizenAsync() => HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

    [Fact]
    public async Task Announcements_have_their_own_page_without_sample_labels()
    {
        var anonymous = factory.CreateBrowser();
        var html = WebUtility.HtmlDecode(await anonymous.GetStringAsync("/Announcements"));
        var title = await factory.WithDbAsync(db => db.Announcements.Where(a => a.DemoKey == "water").Select(a => a.Title).SingleAsync());
        Assert.Contains(title, html);
        Assert.DoesNotContain("Örnek", html);
        Assert.DoesNotContain("id=\"district\"", html);           // following a district needs a citizen
        Assert.DoesNotContain(title, WebUtility.HtmlDecode(await anonymous.GetStringAsync("/")));

        using var citizen = await CitizenAsync();
        Assert.Contains("id=\"district\"", await citizen.GetStringAsync("/Settings"));
        var notices = await citizen.GetStringAsync("/Announcements");
        Assert.DoesNotContain("id=\"district\"", notices);
        Assert.Contains("name=\"institution\"", notices);
        Assert.Contains("href=\"/Settings\"", notices);
    }

    [Fact]
    public async Task Nearby_alerts_live_on_Explore()
    {
        using var citizen = await CitizenAsync();
        Assert.Contains("id=\"nearToggle\"", await citizen.GetStringAsync("/Explore"));
        Assert.DoesNotContain("id=\"nearToggle\"", await citizen.GetStringAsync("/"));
        Assert.DoesNotContain("id=\"nearToggle\"", await citizen.GetStringAsync("/Notifications"));
    }

    [Fact]
    public async Task Resolution_times_sit_above_the_recent_reports_on_the_landing_page()
    {
        var html = await factory.CreateBrowser().GetStringAsync("/");
        var speed = html.IndexOf("id=\"speed\"", StringComparison.Ordinal);
        Assert.True(speed > 0);
        Assert.True(speed < html.IndexOf("tab=solved", speed, StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_wizard_has_a_suggestion_card_and_asks_no_consent()
    {
        using var citizen = await CitizenAsync();
        var html = await citizen.GetStringAsync("/Incidents/Create");
        Assert.Contains("id=\"urbanCard\"", html);
        Assert.DoesNotContain("urbanCloud", html);
        var panel = await citizen.GetStringAsync("/Messages/AssistantPanel");
        Assert.DoesNotContain("Gemini", panel);
        Assert.DoesNotContain("name=\"cloud\"", panel);
        Assert.Contains("data-chat-prompt", panel);

        var answer = await HttpHelpers.PostFormAsync(citizen, "/Incidents/Create", "/Assistant/Ask",
            new() { ["question"] = "Yolun durumu çok kötü, derin bir çukur var" });
        var json = await answer.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"categoryId\":null", json);      // a description is never read as a status question
    }

    [Fact]
    public async Task Request_lists_have_a_search_box_and_the_dashboard_its_summary()
    {
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var list = await staff.GetStringAsync("/Institution/Incidents");
        Assert.Contains("filter-search", list);
        Assert.DoesNotContain("/Archive", list);
        Assert.Contains("week-bars", await staff.GetStringAsync("/Institution"));
    }

    [Fact]
    public async Task A_visitor_gets_the_assistant_and_the_nearby_card_without_an_alert_invitation()
    {
        using var visitor = factory.CreateClient();
        var explore = await visitor.GetStringAsync("/Explore");
        Assert.Contains("urbanToggle", explore);
        Assert.Contains("id=\"nearby\"", explore);
        Assert.DoesNotContain("notify-invite", explore);
        Assert.Contains("urbanToggle", await visitor.GetStringAsync("/Account/Register"));
        Assert.Contains("data-guest", await visitor.GetStringAsync("/GuestAssistant/Panel"));

        var response = await HttpHelpers.PostFormAsync(visitor, "/", "/GuestAssistant/Ask", new() { ["question"] = "Nasıl kayıt olurum?" });
        var answer = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("/Account/Register", answer);
    }

    [Fact]
    public async Task The_announcements_can_be_narrowed_to_an_institution()
    {
        using var visitor = factory.CreateClient();
        var (institution, mine, other) = await factory.WithDbAsync(async db =>
        {
            var water = await db.Announcements.Where(a => a.DemoKey == "water").Select(a => new { a.Id, a.InstitutionId }).SingleAsync();
            var another = await db.Announcements.Where(a => a.DemoKey != null && a.InstitutionId != water.InstitutionId).Select(a => a.Id).FirstAsync();
            return (water.InstitutionId, water.Id, another);
        });

        var page = await visitor.GetStringAsync("/Announcements?institution=" + institution);

        Assert.Contains($"/Announcements/Details/{mine}\"", page);
        Assert.DoesNotContain($"/Announcements/Details/{other}\"", page);
    }

    [Fact]
    public async Task The_privacy_notice_is_linked_from_registration_and_footer()
    {
        var client = factory.CreateBrowser();
        var notice = WebUtility.HtmlDecode(await client.GetStringAsync("/Home/Privacy"));
        Assert.Contains("Gemini", notice);
        Assert.Contains("KVKK", notice);
        var register = await client.GetStringAsync("/Account/Register");
        Assert.Contains("href='/Home/Privacy'", register);
        Assert.DoesNotContain("yer tutucu", WebUtility.HtmlDecode(register));
        Assert.Contains("href=\"/Home/Privacy\"", await client.GetStringAsync("/"));
    }

    [Fact]
    public async Task Withdrawing_a_notice_asks_for_confirmation()
    {
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var page = await staff.GetStringAsync("/Institution/Announcements");
        Assert.Contains("data-confirm=", page);
        Assert.Contains("id=\"confirmModal\"", page);
    }
}
