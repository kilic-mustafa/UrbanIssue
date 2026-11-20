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

    private async Task<HttpResponseMessage> PostMessageAsync(HttpClient client, int incidentId, string body)
    {
        var page = await client.GetAsync($"/Incidents/Details/{incidentId}");
        var token = HttpHelpers.ExtractToken(await page.Content.ReadAsStringAsync());
        return await client.PostAsync($"/Incidents/Message/{incidentId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = body, ["__RequestVerificationToken"] = token }));
    }

    // ---------------- the service ----------------

    [Fact]
    public async Task A_message_is_saved_and_every_active_user_of_the_institution_is_told()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));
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
        var elifs = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));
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
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));
        var before = await factory.WithDbAsync(db => db.Messages.CountAsync());

        Assert.Equal(SendMessageOutcome.Invalid, await SendAsync(incident.CitizenId, incident.Id, body));
        Assert.Equal(before, await factory.WithDbAsync(db => db.Messages.CountAsync()));
    }

    [Fact]
    public async Task The_length_limit_is_one_thousand_characters()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));

        Assert.Equal(SendMessageOutcome.Invalid, await SendAsync(incident.CitizenId, incident.Id, Marker + new string('a', IncidentMessageService.MaxLength)));
        Assert.Equal(SendMessageOutcome.Sent, await SendAsync(incident.CitizenId, incident.Id, Marker + new string('a', IncidentMessageService.MaxLength - Marker.Length)));
    }

    // ---------------- the page ----------------

    [Fact]
    public async Task Posting_a_message_returns_to_the_conversation_where_it_appears()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));
        var client = await CitizenAsync();

        var response = await PostMessageAsync(client, incident.Id, Marker + "Teşekkürler <b>ederim</b>");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Incidents/Details/{incident.Id}#messages", HttpHelpers.RedirectPath(response));
        var html = await (await client.GetAsync($"/Incidents/Details/{incident.Id}")).Content.ReadAsStringAsync();
        Assert.Contains("Teşekkürler &lt;b&gt;ederim&lt;/b&gt;", html);   // shown as text, never as markup
        Assert.DoesNotContain("<b>ederim</b>", html);
        Assert.Contains("bubble me", html);
    }

    [Fact]
    public async Task The_conversation_shows_the_messages_of_the_institution_on_the_other_side()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Messages)
            .Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.Messages.Any(m => m.IsFromInstitution)).OrderBy(i => i.Id).FirstAsync());
        var fromInstitution = incident.Messages.First(m => m.IsFromInstitution);

        var html = await (await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}")).Content.ReadAsStringAsync();

        Assert.Contains("bubble them", html);
        Assert.Contains(fromInstitution.Body, WebUtility.HtmlDecode(html));
        Assert.Contains("id=\"msgForm\"", html);
    }

    [Fact]
    public async Task An_incident_without_an_institution_shows_a_note_instead_of_the_form()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId == null));
        var html = await (await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("id=\"msgForm\"", html);
        Assert.Contains("mesajlaşabilirsiniz", html);
    }

    [Fact]
    public async Task Posting_to_someone_elses_incident_is_not_found()
    {
        var elifs = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));
        var mert = await CitizenAsync(MertEmail);
        var own = await OwnIncidentAsync(email: MertEmail);

        var token = HttpHelpers.ExtractToken(await (await mert.GetAsync($"/Incidents/Details/{own.Id}")).Content.ReadAsStringAsync());
        var response = await mert.PostAsync($"/Incidents/Message/{elifs.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = Marker + "x", ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_post_needs_a_citizen_and_the_anti_forgery_token()
    {
        var incident = await OwnIncidentAsync(q => q.Where(i => i.InstitutionId != null));

        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().PostAsync($"/Incidents/Message/{incident.Id}", null)).StatusCode); // visitor: to the sign-in page
        var citizen = await CitizenAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await citizen.PostAsync($"/Incidents/Message/{incident.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = Marker + "x" }))).StatusCode);
    }
}
