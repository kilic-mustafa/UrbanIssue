using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>The Messages page of the institution panel and the side menus of both panels (PROJECT_PLAN 6.6, 6.7, 8.4). Rows added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public partial class InstitutionMessagesTests(AppFactory factory) : IAsyncLifetime
{
    private const string Marker = "inst-message-test ";
    private static readonly IncidentStatus[] Open = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await factory.WithDbAsync(async db =>
        {
            var created = await db.Messages.Where(m => m.Body.StartsWith(Marker)).ToListAsync();
            var incidentIds = created.Select(m => m.IncidentId).Distinct().ToList();
            var since = created.Count == 0 ? DateTime.MaxValue : created.Min(m => m.CreatedAt).AddSeconds(-1);
            db.Notifications.RemoveRange(await db.Notifications.Where(n => n.Type == NotificationType.NewMessage && incidentIds.Contains(n.IncidentId!.Value) && n.CreatedAt >= since).ToListAsync());
            db.Messages.RemoveRange(created);
            await db.SaveChangesAsync();
        });
    }

    private Task<HttpClient> InstitutionAsync() => HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

    private static async Task<string> BodyAsync(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    private Task<int> OwnInstitutionIdAsync() => factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.InstitutionEmail).Select(u => u.InstitutionId!.Value).SingleAsync());

    private async Task<Incident> OwnOpenIncidentAsync()
    {
        var institutionId = await OwnInstitutionIdAsync();
        return await factory.WithDbAsync(db => db.Incidents.Include(i => i.Citizen).Where(i => i.InstitutionId == institutionId && Open.Contains(i.Status)).OrderBy(i => i.Id).FirstAsync());
    }

    private async Task<HttpResponseMessage> PostSendAsync(HttpClient client, int incidentId, string body)
    {
        var page = await client.GetAsync($"/Institution/Messages/Thread/{incidentId}");
        var token = HttpHelpers.ExtractToken(await BodyAsync(page));
        return await client.PostAsync($"/Institution/Messages/Send/{incidentId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = body, ["__RequestVerificationToken"] = token }));
    }

    [GeneratedRegex("href=\"/Institution/Messages/Thread/(\\d+)\"")]
    private static partial Regex ThreadLinkPattern();

    // ---------------- the page ----------------

    [Fact]
    public async Task The_list_has_the_active_incidents_of_the_own_institution_and_nothing_of_the_others()
    {
        var institutionId = await OwnInstitutionIdAsync();
        var expected = await factory.WithDbAsync(db => db.Incidents.Where(i => i.InstitutionId == institutionId && (Open.Contains(i.Status) || i.Messages.Any())).Select(i => i.Id).ToListAsync());
        var foreign = await factory.WithDbAsync(db => db.Incidents.Where(i => i.InstitutionId != institutionId && i.InstitutionId != null).Select(i => i.Id).ToListAsync());
        using var client = await InstitutionAsync();

        var html = await BodyAsync(await client.GetAsync("/Institution/Messages"));

        var ids = ThreadLinkPattern().Matches(html).Select(m => int.Parse(m.Groups[1].Value)).ToList();
        Assert.Equal(expected.Order().ToList(), ids.Order().ToList());
        Assert.DoesNotContain(ids, foreign.Contains);
        Assert.Contains("Bir sorun seç", html);   // the right side asks to pick one
    }

    [Fact]
    public async Task A_conversation_of_the_own_institution_opens_with_the_citizen_and_the_messages()
    {
        var incident = await OwnOpenIncidentAsync();
        using var client = await InstitutionAsync();

        var html = WebUtility.HtmlDecode(await BodyAsync(await client.GetAsync($"/Institution/Messages/Thread/{incident.Id}")));

        Assert.Contains(incident.Citizen.FullName, html);
        Assert.Contains("id=\"msgForm\"", html);                   // an active incident can be answered
        Assert.Contains($"action=\"/Institution/Messages/Send/{incident.Id}\"", html);
        Assert.Contains($"href=\"/Institution/Incidents/Details/{incident.Id}\"", html);   // a link to the request
    }

    [Fact]
    public async Task Another_institutions_incident_and_unknown_ones_are_a_404()
    {
        var institutionId = await OwnInstitutionIdAsync();
        var foreign = await factory.WithDbAsync(db => db.Incidents.Where(i => i.InstitutionId != institutionId && i.InstitutionId != null).OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());
        using var client = await InstitutionAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Institution/Messages/Thread/{foreign}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Institution/Messages/Thread/999999")).StatusCode);
    }

    [Fact]
    public async Task Citizens_and_visitors_cannot_open_the_page()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(await citizen.GetAsync("/Institution/Messages")));
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(await factory.CreateBrowser().GetAsync("/Institution/Messages")));
    }

    // ---------------- sending ----------------

    [Fact]
    public async Task The_institution_writes_to_the_citizen_who_is_told_and_sees_the_message_as_its_own()
    {
        var incident = await OwnOpenIncidentAsync();
        using var client = await InstitutionAsync();
        var before = await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.UserId == incident.CitizenId && n.Type == NotificationType.NewMessage && n.IncidentId == incident.Id));

        var response = await PostSendAsync(client, incident.Id, "  " + Marker + "we are on it  ");

        Assert.Equal($"/Institution/Messages/Thread/{incident.Id}", HttpHelpers.RedirectPath(response));
        var saved = await factory.WithDbAsync(db => db.Messages.SingleAsync(m => m.IncidentId == incident.Id && m.Body == Marker + "we are on it"));
        Assert.True(saved.IsFromInstitution);
        Assert.Equal(1 + before, await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.UserId == incident.CitizenId && n.Type == NotificationType.NewMessage && n.IncidentId == incident.Id)));
        var html = await BodyAsync(await client.GetAsync($"/Institution/Messages/Thread/{incident.Id}"));
        Assert.Matches("<div class=\"bubble me\">\\s*<div class=\"who\">[^<]+</div>" + Regex.Escape(Marker + "we are on it"), html);
    }

    [Fact]
    public async Task An_empty_message_is_not_stored()
    {
        var incident = await OwnOpenIncidentAsync();
        using var client = await InstitutionAsync();
        var before = await factory.WithDbAsync(db => db.Messages.CountAsync(m => m.IncidentId == incident.Id));

        await PostSendAsync(client, incident.Id, "   ");

        Assert.Equal(before, await factory.WithDbAsync(db => db.Messages.CountAsync(m => m.IncidentId == incident.Id)));
    }

    [Fact]
    public async Task A_closed_conversation_can_be_read_but_not_continued()
    {
        var institutionId = await OwnInstitutionIdAsync();
        var closed = await factory.WithDbAsync(db => db.Incidents.Where(i => i.InstitutionId == institutionId && !Open.Contains(i.Status) && i.Messages.Any()).Select(i => i.Id).FirstOrDefaultAsync());
        if (closed == 0)
        {
            // no sample conversation is closed: make one, and put it back afterwards
            var open = await OwnOpenIncidentAsync();
            await factory.WithDbAsync(async db =>
            {
                var incident = await db.Incidents.FindAsync(open.Id);
                incident!.Status = IncidentStatus.Solved;
                db.Messages.Add(new Message { IncidentId = open.Id, SenderId = open.CitizenId, IsFromInstitution = false, Body = Marker + "closed one", CreatedAt = DateTime.UtcNow });
                await db.SaveChangesAsync();
            });
            closed = open.Id;
            try { await AssertClosedAsync(closed); }
            finally { await factory.WithDbAsync(async db => { (await db.Incidents.FindAsync(open.Id))!.Status = open.Status; await db.SaveChangesAsync(); }); }
            return;
        }
        await AssertClosedAsync(closed);
    }

    private async Task AssertClosedAsync(int incidentId)
    {
        using var client = await InstitutionAsync();
        var before = await factory.WithDbAsync(db => db.Messages.CountAsync(m => m.IncidentId == incidentId));

        var page = WebUtility.HtmlDecode(await BodyAsync(await client.GetAsync($"/Institution/Messages/Thread/{incidentId}")));
        Assert.DoesNotContain("id=\"msgForm\"", page);             // no form on a closed conversation
        Assert.Contains("yalnızca okunabilir", page);

        // a forged post is refused on the server too
        var anyPage = await BodyAsync(await client.GetAsync("/Institution/Messages"));
        var token = HttpHelpers.ExtractToken(anyPage.Contains("__RequestVerificationToken") ? anyPage : await BodyAsync(await client.GetAsync("/Profile")));
        await client.PostAsync($"/Institution/Messages/Send/{incidentId}", new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = Marker + "forged", ["__RequestVerificationToken"] = token }));
        Assert.Equal(before, await factory.WithDbAsync(db => db.Messages.CountAsync(m => m.IncidentId == incidentId)));
    }

    [Fact]
    public async Task Another_institutions_incident_cannot_be_written_to()
    {
        var institutionId = await OwnInstitutionIdAsync();
        var foreign = await factory.WithDbAsync(db => db.Incidents.Where(i => i.InstitutionId != institutionId && i.InstitutionId != null && Open.Contains(i.Status)).OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());
        using var client = await InstitutionAsync();
        var token = HttpHelpers.ExtractToken(await BodyAsync(await client.GetAsync("/Institution/Messages")));
        var before = await factory.WithDbAsync(db => db.Messages.CountAsync(m => m.IncidentId == foreign));

        var response = await client.PostAsync($"/Institution/Messages/Send/{foreign}", new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = Marker + "not mine", ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await factory.WithDbAsync(db => db.Messages.CountAsync(m => m.IncidentId == foreign)));
    }

    // ---------------- the side menus ----------------

    [Fact]
    public async Task The_institution_menu_lists_dashboard_requests_map_and_messages_in_that_order_without_the_public_site_card()
    {
        using var client = await InstitutionAsync();

        var html = await BodyAsync(await client.GetAsync("/Institution"));

        var order = new[] { "/Institution\"", "/Institution/Incidents\"", "/Institution/Incidents/Map", "/Institution/Messages" }
            .Select(p => html.IndexOf($"href=\"{p}", StringComparison.Ordinal)).ToList();
        Assert.All(order, i => Assert.True(i > 0));
        Assert.Equal(order.Order().ToList(), order);
        Assert.DoesNotContain("side-note", html);                  // the "public site" card left the menu
        Assert.Contains("data-msg-count", html);                   // the unread badge of the messages item
        // "Go to Explore" is the last item of the side menu; notifications and profile are only in the top bar
        var side = html[html.IndexOf("<aside class=\"panel-side\"", StringComparison.Ordinal)..html.IndexOf("</aside>", StringComparison.Ordinal)];
        Assert.Contains("side-explore", side);
        Assert.DoesNotContain("href=\"/Notifications", side);
        Assert.DoesNotContain("href=\"/Profile", side);
        var top = html[html.IndexOf("class=\"panel-top\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain("panel-explore", top);
        Assert.DoesNotContain("/Explore", top[top.IndexOf("dropdown-menu", StringComparison.Ordinal)..top.IndexOf("</header>", StringComparison.Ordinal)]);
    }

    [Fact]
    public async Task The_admin_menu_has_the_all_incidents_before_the_map_and_citizens_first_under_management()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);

        var html = await BodyAsync(await client.GetAsync("/Admin"));

        int At(string href) => html.IndexOf($"href=\"{href}", StringComparison.Ordinal);
        Assert.True(At("/Admin/Incidents\"") > 0 && At("/Admin/Incidents\"") < At("/Admin/Incidents/Map"), "all incidents come before the map");
        var management = html.IndexOf("Yönetim", StringComparison.Ordinal);
        Assert.True(At("/Admin/Citizens") > management && At("/Admin/Citizens") < At("/Admin/Institutions"), "citizens come first under Management");
        Assert.DoesNotContain("side-note", html);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/Incidents/Map")).StatusCode);
    }
}
