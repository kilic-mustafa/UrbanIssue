using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>The citizen's side of the conversation with the institution (PROJECT_PLAN 6.6, 6.7). Messages and notifications added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class MessageTests(AppFactory factory) : IAsyncLifetime
{
    private const string MertEmail = "mert@example.com";
    private const string Marker = "message-test ";

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await factory.WithDbAsync(async db =>
        {
            var created = await db.Messages.Where(m => m.Body.StartsWith(Marker)).Include(m => m.Incident).ToListAsync();
            var incidentIds = created.Select(m => m.IncidentId).Distinct().ToList();
            var since = created.Count == 0 ? DateTime.MaxValue : created.Min(m => m.CreatedAt).AddSeconds(-1);
            db.Notifications.RemoveRange(await db.Notifications.Where(n => n.Type == NotificationType.NewMessage && incidentIds.Contains(n.IncidentId!.Value) && n.CreatedAt >= since).ToListAsync());
            db.Messages.RemoveRange(created);
            await db.SaveChangesAsync();
        });
    }

    // ---------------- helpers ----------------

    private Task<Incident> OwnIncidentAsync(Func<IQueryable<Incident>, IQueryable<Incident>>? filter = null, string email = AppFactory.CitizenEmail)
        => factory.WithDbAsync(db => (filter ?? (q => q))(db.Incidents.Include(i => i.Citizen).Where(i => i.Citizen.Email == email)).OrderBy(i => i.Id).FirstAsync());

    private async Task<SendMessageOutcome> SendAsync(string citizenId, int incidentId, string? body)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IncidentMessageService>().SendFromCitizenAsync(citizenId, incidentId, body);
    }

    private Task<HttpClient> CitizenAsync(string email = AppFactory.CitizenEmail) => HttpHelpers.SignedInClientAsync(factory, email, AppFactory.DemoPassword);

    private async Task<HttpResponseMessage> PostSendAsync(HttpClient client, int incidentId, string body, string? pageUrl = null)
    {
        var page = await client.GetAsync(pageUrl ?? $"/Messages/Thread/{incidentId}");
        var token = HttpHelpers.ExtractToken(await page.Content.ReadAsStringAsync());
        return await client.PostAsync($"/Messages/Send/{incidentId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = body, ["__RequestVerificationToken"] = token }));
    }

    // ---------------- the service ----------------

    [Fact]
    public async Task A_message_is_saved_and_every_active_user_of_the_institution_is_told()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null && (i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress)));
        var recipients = await factory.WithDbAsync(db => db.Users.Where(u => u.InstitutionId == incident.InstitutionId && u.IsActive).Select(u => u.Id).ToListAsync());
        Assert.NotEmpty(recipients);
        var unreadBefore = await factory.WithDbAsync(db => db.Notifications.CountAsync(n => recipients.Contains(n.UserId) && n.Type == NotificationType.NewMessage && n.IncidentId == incident.Id));

        var outcome = await SendAsync(incident.CitizenId, incident.Id, Marker + "  Merhaba  ");

        Assert.Equal(SendMessageOutcome.Sent, outcome);
        await factory.WithDbAsync(async db =>
        {
            var message = await db.Messages.SingleAsync(m => m.IncidentId == incident.Id && m.Body.StartsWith(Marker));
            Assert.Equal(Marker + "  Merhaba", message.Body);   // trimmed
            Assert.False(message.IsFromInstitution);
            Assert.Equal(incident.CitizenId, message.SenderId);

            var told = await db.Notifications.Where(n => n.Type == NotificationType.NewMessage && n.IncidentId == incident.Id && recipients.Contains(n.UserId)).CountAsync();
            Assert.Equal(unreadBefore + recipients.Count, told);
            Assert.False(await db.Notifications.AnyAsync(n => n.UserId == incident.CitizenId && n.Type == NotificationType.NewMessage && n.IncidentId == incident.Id && n.CreatedAt > message.CreatedAt.AddSeconds(-5)));
        });
    }

    [Fact]
    public async Task Another_citizens_incident_is_not_found_and_nothing_is_saved()
    {
        var elifs = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null && (i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress)));
        var mert = await factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Email == MertEmail));
        var before = await factory.WithDbAsync(db => db.Messages.CountAsync());

        Assert.Equal(SendMessageOutcome.NotFound, await SendAsync(mert.Id, elifs.Id, Marker + "x"));
        Assert.Equal(SendMessageOutcome.NotFound, await SendAsync(mert.Id, 999_999, Marker + "x"));
        Assert.Equal(before, await factory.WithDbAsync(db => db.Messages.CountAsync()));
    }

    [Fact]
    public async Task An_incident_without_an_institution_cannot_receive_messages()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId == null)); // Elif's "Gürültü" report waits in the admin queue
        Assert.Equal(SendMessageOutcome.NoInstitution, await SendAsync(incident.CitizenId, incident.Id, Marker + "x"));
        Assert.False(await factory.WithDbAsync(db => db.Messages.AnyAsync(m => m.IncidentId == incident.Id && m.Body.StartsWith(Marker))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task An_empty_message_is_invalid(string? body)
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null && (i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress)));
        var before = await factory.WithDbAsync(db => db.Messages.CountAsync());

        Assert.Equal(SendMessageOutcome.Invalid, await SendAsync(incident.CitizenId, incident.Id, body));
        Assert.Equal(before, await factory.WithDbAsync(db => db.Messages.CountAsync()));
    }

    [Fact]
    public async Task The_length_limit_is_one_thousand_characters()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null && (i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress)));

        Assert.Equal(SendMessageOutcome.Invalid, await SendAsync(incident.CitizenId, incident.Id, Marker + new string('a', IncidentMessageService.MaxLength)));
        Assert.Equal(SendMessageOutcome.Sent, await SendAsync(incident.CitizenId, incident.Id, Marker + new string('a', IncidentMessageService.MaxLength - Marker.Length)));
    }

    [Fact]
    public async Task A_closed_incident_cannot_receive_messages()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.Status == IncidentStatus.Solved && i.InstitutionId != null));
        Assert.Equal(SendMessageOutcome.Closed, await SendAsync(incident.CitizenId, incident.Id, Marker + "x"));
        Assert.False(await factory.WithDbAsync(db => db.Messages.AnyAsync(m => m.IncidentId == incident.Id && m.Body.StartsWith(Marker))));
    }

    // ---------------- the page ----------------

    private static readonly IncidentStatus[] OpenStatuses = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    private Task<Incident> ActiveWithMessagesAsync() => factory.WithDbAsync(db => db.Incidents.Include(i => i.Messages).Include(i => i.Institution)
        .Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.InstitutionId != null && OpenStatuses.Contains(i.Status) && i.Messages.Any(m => m.IsFromInstitution)).OrderBy(i => i.Id).FirstAsync());

    [Fact]
    public async Task The_list_shows_only_the_incidents_of_the_citizen_that_have_messages()
    {
        var all = await factory.WithDbAsync(db => db.Incidents.AsNoTracking().Include(i => i.Messages).Where(i => i.Citizen.Email == AppFactory.CitizenEmail).ToListAsync());
        var shown = all.Where(i => i.InstitutionId != null && i.Messages.Count > 0).ToList();
        var hidden = all.Except(shown).ToList();
        Assert.NotEmpty(shown);
        Assert.NotEmpty(hidden);   // the ones nobody has written to yet (and the one still in the admin queue)

        var html = WebUtility.HtmlDecode(await (await (await CitizenAsync()).GetAsync("/Messages")).Content.ReadAsStringAsync());

        foreach (var incident in shown) Assert.Contains($"/Messages/Thread/{incident.Id}\"", html);
        foreach (var incident in hidden) Assert.DoesNotContain($"/Messages/Thread/{incident.Id}\"", html);
        Assert.Contains("Bir sorun seç", html);   // nothing chosen yet
    }

    [Fact]
    public async Task A_conversation_shows_both_sides_and_marks_the_chosen_incident_in_the_list()
    {
        var incident = await ActiveWithMessagesAsync();
        var fromInstitution = incident.Messages.First(m => m.IsFromInstitution);

        var html = WebUtility.HtmlDecode(await (await (await CitizenAsync()).GetAsync($"/Messages/Thread/{incident.Id}")).Content.ReadAsStringAsync());

        Assert.Contains("bubble them", html);
        Assert.Contains(fromInstitution.Body, html);
        Assert.Contains("id=\"msgForm\"", html);
        Assert.Contains(incident.Institution!.Name, html);
        Assert.Contains("thread active", html);
    }

    [Fact]
    public async Task Another_citizens_unassigned_or_silent_closed_incident_has_no_conversation()
    {
        var mert = await CitizenAsync(MertEmail);
        var elifs = await ActiveWithMessagesAsync();
        var closed = await OwnIncidentAsync(q => q.Where(i => i.Status == IncidentStatus.Solved && !i.Messages.Any()));
        var unassigned = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId == null));
        var elif = await CitizenAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await mert.GetAsync($"/Messages/Thread/{elifs.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/Messages/Thread/{closed.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync($"/Messages/Thread/{unassigned.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync("/Messages/Thread/999999")).StatusCode);
    }

    [Fact]
    public async Task Sending_returns_to_the_conversation_where_the_message_appears_as_text()
    {
        var incident = await ActiveWithMessagesAsync();
        var client = await CitizenAsync();

        var response = await PostSendAsync(client, incident.Id, Marker + "Teşekkürler <b>ederim</b>");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Messages/Thread/{incident.Id}", HttpHelpers.RedirectPath(response));
        var html = await (await client.GetAsync($"/Messages/Thread/{incident.Id}")).Content.ReadAsStringAsync();
        Assert.Contains("Teşekkürler &lt;b&gt;ederim&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>ederim</b>", html);
        Assert.Contains("bubble me", html);
    }

    [Fact]
    public async Task Opening_a_conversation_reads_its_new_message_notifications_and_the_bell_count_has_a_messages_part()
    {
        var incident = await ActiveWithMessagesAsync();
        var userId = incident.CitizenId;
        var marker = DateTime.UtcNow.AddYears(5); // a creation time no seeded row has, so the cleanup finds only this row
        await factory.WithDbAsync(async db =>
        {
            db.Notifications.Add(new Notification { UserId = userId, IncidentId = incident.Id, Type = NotificationType.NewMessage, IsRead = false, CreatedAt = marker });
            await db.SaveChangesAsync();
        });
        try
        {
            var client = await CitizenAsync();
            Assert.Matches("\"messages\":[1-9]", await (await client.GetAsync("/Notifications/UnreadCount")).Content.ReadAsStringAsync());

            await client.GetAsync($"/Messages/Thread/{incident.Id}");

            Assert.False(await factory.WithDbAsync(db => db.Notifications.AnyAsync(n => n.UserId == userId && n.IncidentId == incident.Id && n.Type == NotificationType.NewMessage && n.CreatedAt == marker && !n.IsRead)));
        }
        finally
        {
            await factory.WithDbAsync(async db =>
            {
                db.Notifications.RemoveRange(await db.Notifications.Where(n => n.UserId == userId && n.CreatedAt == marker).ToListAsync());
                await db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    public async Task Posting_to_someone_elses_incident_is_not_found()
    {
        var elifs = await ActiveWithMessagesAsync();
        var mert = await CitizenAsync(MertEmail);

        var response = await PostSendAsync(mert, elifs.Id, Marker + "x", pageUrl: "/Messages");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_post_needs_a_citizen_and_the_anti_forgery_token()
    {
        var incident = await ActiveWithMessagesAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().PostAsync($"/Messages/Send/{incident.Id}", null)).StatusCode); // visitor: to the sign-in page
        var citizen = await CitizenAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await citizen.PostAsync($"/Messages/Send/{incident.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = Marker + "x" }))).StatusCode);
    }

    [Fact]
    public async Task The_incident_details_have_no_messaging_any_more()
    {
        var incident = await ActiveWithMessagesAsync();
        var client = await CitizenAsync();

        var html = await (await client.GetAsync($"/Incidents/Details/{incident.Id}")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("id=\"msgForm\"", html);
        var token = HttpHelpers.ExtractToken(await (await client.GetAsync("/Messages")).Content.ReadAsStringAsync());
        var response = await client.PostAsync($"/Incidents/Message/{incident.Id}", new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = "x", ["__RequestVerificationToken"] = token }));
        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode); // the old post address no longer saves anything (405)
        Assert.False(await factory.WithDbAsync(db => db.Messages.AnyAsync(m => m.IncidentId == incident.Id && m.Body == "x")));
    }

    [Fact]
    public async Task A_closed_incident_with_a_conversation_is_listed_in_the_archive_and_can_be_read_but_not_continued()
    {
        var closed = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Messages)
            .Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.InstitutionId != null && i.Status == IncidentStatus.Solved && i.Messages.Any()).OrderBy(i => i.Id).FirstOrDefaultAsync());
        if (closed is null)
        {
            closed = await factory.WithDbAsync(async db =>
            {
                var solved = await db.Incidents.Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.InstitutionId != null && i.Status == IncidentStatus.Solved).OrderBy(i => i.Id).FirstAsync();
                var sender = await db.Users.Where(u => u.InstitutionId == solved.InstitutionId).Select(u => u.Id).FirstAsync();
                db.Messages.Add(new Message { IncidentId = solved.Id, SenderId = sender, IsFromInstitution = true, Body = Marker + "kapanmadan once", CreatedAt = DateTime.UtcNow.AddDays(-30) });
                await db.SaveChangesAsync();
                return solved;
            });
        }
        var client = await CitizenAsync();

        var list = WebUtility.HtmlDecode(await (await client.GetAsync("/Messages")).Content.ReadAsStringAsync());
        var thread = await client.GetAsync($"/Messages/Thread/{closed.Id}");
        var html = WebUtility.HtmlDecode(await thread.Content.ReadAsStringAsync());

        Assert.Contains($"/Messages/Thread/{closed.Id}\"", list);
        Assert.Contains("Kapanan sorunlar", list);
        Assert.Equal(HttpStatusCode.OK, thread.StatusCode);
        Assert.DoesNotContain("id=\"msgForm\"", html);
        Assert.Contains("yalnızca okunabilir", html);
        Assert.Equal(SendMessageOutcome.Closed, await SendAsync(closed.CitizenId, closed.Id, Marker + "x"));
    }
}
