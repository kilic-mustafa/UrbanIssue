using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>Public comments and the "Yorumlar" tab of the own detail page (PROJECT_PLAN 6.5, 6.6). Comments and notifications added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class CommentTests(AppFactory factory) : IAsyncLifetime
{
    private const string MertEmail = "mert@example.com";
    private const string Marker = "comment-test ";

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await factory.WithDbAsync(async db =>
        {
            var created = await db.Comments.Where(c => c.Body.StartsWith(Marker)).ToListAsync();
            var incidentIds = created.Select(c => c.IncidentId).Distinct().ToList();
            var since = created.Count == 0 ? DateTime.MaxValue : created.Min(c => c.CreatedAt).AddSeconds(-1);
            db.Notifications.RemoveRange(await db.Notifications.Where(n => n.Type == NotificationType.NewComment && incidentIds.Contains(n.IncidentId!.Value) && n.CreatedAt >= since).ToListAsync());
            db.Comments.RemoveRange(created);
            await db.SaveChangesAsync();
        });
    }

    private Task<Incident> PublicOwnIncidentAsync(string email = AppFactory.CitizenEmail)
        => factory.WithDbAsync(db => db.Incidents.Include(i => i.Citizen).Where(i => i.Citizen.Email == email && i.IsPublic).OrderBy(i => i.Id).FirstAsync());

    private Task<string> UserIdAsync(string email) => factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private async Task<CommentOutcome> AddAsync(string userId, int incidentId, string? body)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IncidentCommentService>().AddAsync(userId, incidentId, body);
    }

    private Task<HttpClient> CitizenAsync(string email = AppFactory.CitizenEmail) => HttpHelpers.SignedInClientAsync(factory, email, AppFactory.DemoPassword);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string pageUrl, string url, Dictionary<string, string> fields)
        => await HttpHelpers.PostFormAsync(client, pageUrl, url, fields);

    // ---------------- the service ----------------

    [Fact]
    public async Task Another_citizen_comments_and_the_owner_is_told()
    {
        var incident = await PublicOwnIncidentAsync();
        var mert = await UserIdAsync(MertEmail);

        Assert.Equal(CommentOutcome.Added, await AddAsync(mert, incident.Id, "  " + Marker + "güzel  "));

        await factory.WithDbAsync(async db =>
        {
            var comment = await db.Comments.SingleAsync(c => c.IncidentId == incident.Id && c.Body.StartsWith(Marker));
            Assert.Equal(Marker + "güzel", comment.Body);   // trimmed
            Assert.Equal(mert, comment.UserId);
            Assert.True(await db.Notifications.AnyAsync(n => n.UserId == incident.CitizenId && n.IncidentId == incident.Id && n.Type == NotificationType.NewComment && n.CreatedAt >= comment.CreatedAt.AddSeconds(-2)));
        });
    }

    [Fact]
    public async Task The_owner_can_comment_on_the_own_incident_without_a_notification_for_themselves()
    {
        var incident = await PublicOwnIncidentAsync();
        var before = await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.UserId == incident.CitizenId && n.Type == NotificationType.NewComment));

        Assert.Equal(CommentOutcome.Added, await AddAsync(incident.CitizenId, incident.Id, Marker + "kendi yorumum"));

        Assert.Equal(before, await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.UserId == incident.CitizenId && n.Type == NotificationType.NewComment)));
    }

    [Fact]
    public async Task A_private_or_unknown_incident_cannot_be_commented()
    {
        var privateIncident = await factory.WithDbAsync(db => db.Incidents.Where(i => !i.IsPublic).OrderBy(i => i.Id).FirstAsync());
        var mert = await UserIdAsync(MertEmail);

        Assert.Equal(CommentOutcome.NotFound, await AddAsync(mert, privateIncident.Id, Marker + "x"));
        Assert.Equal(CommentOutcome.NotFound, await AddAsync(mert, 999_999, Marker + "x"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task An_empty_comment_is_invalid(string? body)
    {
        var incident = await PublicOwnIncidentAsync();
        Assert.Equal(CommentOutcome.Invalid, await AddAsync(incident.CitizenId, incident.Id, body));
    }

    [Fact]
    public async Task The_comment_limit_is_five_hundred_characters()
    {
        var incident = await PublicOwnIncidentAsync();

        Assert.Equal(CommentOutcome.Invalid, await AddAsync(incident.CitizenId, incident.Id, Marker + new string('a', IncidentCommentService.MaxLength)));
        Assert.Equal(CommentOutcome.Added, await AddAsync(incident.CitizenId, incident.Id, Marker + new string('a', IncidentCommentService.MaxLength - Marker.Length)));
    }

    // ---------------- the pages ----------------

    [Fact]
    public async Task The_form_on_the_own_page_saves_the_comment_and_returns_to_the_comments_tab()
    {
        var incident = await PublicOwnIncidentAsync();
        var client = await CitizenAsync();
        var page = $"/Incidents/Details/{incident.Id}";

        var response = await PostAsync(client, page, $"/Explore/Comment/{incident.Id}", new() { ["body"] = Marker + "Teşekkürler <i>çok</i>", ["returnUrl"] = page });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(page + "#comments", HttpHelpers.RedirectPath(response));
        var html = await (await client.GetAsync(page)).Content.ReadAsStringAsync();
        Assert.Contains("Teşekkürler &lt;i&gt;çok&lt;/i&gt;", html);
        Assert.DoesNotContain("<i>çok</i>", html);
        Assert.Contains("badge-pill tone-blue ms-1", html);   // the owner badge on the own comment
    }

    [Fact]
    public async Task A_foreign_return_address_is_ignored()
    {
        var incident = await PublicOwnIncidentAsync();
        var client = await CitizenAsync();

        var response = await PostAsync(client, $"/Incidents/Details/{incident.Id}", $"/Explore/Comment/{incident.Id}", new() { ["body"] = Marker + "x", ["returnUrl"] = "https://evil.example/steal" });

        Assert.Equal($"/Explore/Details/{incident.Id}#comments", HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task Only_the_author_can_delete_a_comment()
    {
        var incident = await PublicOwnIncidentAsync();
        var elif = await CitizenAsync();
        var mert = await CitizenAsync(MertEmail);
        var page = $"/Incidents/Details/{incident.Id}";
        await PostAsync(elif, page, $"/Explore/Comment/{incident.Id}", new() { ["body"] = Marker + "silinecek", ["returnUrl"] = page });
        var comment = await factory.WithDbAsync(db => db.Comments.SingleAsync(c => c.IncidentId == incident.Id && c.Body == Marker + "silinecek"));

        var otherMertsPage = $"/Incidents/Details/{(await PublicOwnIncidentAsync(MertEmail)).Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(mert, otherMertsPage, $"/Explore/DeleteComment/{comment.Id}", new() { ["returnUrl"] = otherMertsPage })).StatusCode);
        Assert.True(await factory.WithDbAsync(db => db.Comments.AnyAsync(c => c.Id == comment.Id)));

        var deleted = await PostAsync(elif, page, $"/Explore/DeleteComment/{comment.Id}", new() { ["returnUrl"] = page });
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Comments.AnyAsync(c => c.Id == comment.Id)));
    }

    [Fact]
    public async Task The_own_page_lists_the_comments_with_their_count_on_the_tab()
    {
        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Comments).Include(i => i.Citizen)
            .Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.IsPublic && i.Comments.Count > 0).OrderBy(i => i.Id).FirstAsync());

        var html = WebUtility.HtmlDecode(await (await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}")).Content.ReadAsStringAsync());

        Assert.Contains($"<span class=\"n\">{incident.Comments.Count}</span>", html);
        foreach (var comment in incident.Comments) Assert.Contains(comment.Body, html);
        Assert.Contains("id=\"cmForm\"", html);
    }

    [Fact]
    public async Task Comment_endpoints_need_a_signed_in_citizen_and_the_token()
    {
        var incident = await PublicOwnIncidentAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().PostAsync($"/Explore/Comment/{incident.Id}", null)).StatusCode);
        var citizen = await CitizenAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await citizen.PostAsync($"/Explore/Comment/{incident.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["body"] = Marker + "x" }))).StatusCode);
    }
}
