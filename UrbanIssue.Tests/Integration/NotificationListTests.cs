using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Controllers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>The notification list, opening a notification and "mark all read" (PROJECT_PLAN 6.6, 7.1). Each test uses its own new citizen, so seeded notifications stay as they are.</summary>
[Collection(IntegrationCollection.Name)]
public class NotificationListTests(AppFactory factory) : IAsyncLifetime
{
    private readonly List<string> _users = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await factory.WithDbAsync(async db =>
        {
            db.Notifications.RemoveRange(await db.Notifications.Where(n => _users.Contains(n.UserId)).ToListAsync());
            await db.SaveChangesAsync();
        });
        foreach (var id in _users) if (await manager.FindByIdAsync(id) is { } user) await manager.DeleteAsync(user);
    }

    // ---------------- helpers ----------------

    private async Task<(HttpClient Client, string UserId)> NewCitizenAsync()
    {
        var email = $"notif-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateBrowser();
        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Bildirim Deneme", ["Email"] = email, ["Password"] = "Pass1234a", ["ConfirmPassword"] = "Pass1234a", ["AcceptKvkk"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var id = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        _users.Add(id);
        return (client, id);
    }

    private Task<Incident> AnIncidentAsync() => factory.WithDbAsync(db => db.Incidents.Include(i => i.Category).Where(i => i.InstitutionId != null).OrderBy(i => i.Id).FirstAsync());

    private async Task<List<int>> AddAsync(string userId, int incidentId, params (NotificationType Type, bool IsRead, int MinutesAgo)[] items)
        => await factory.WithDbAsync(async db =>
        {
            var added = items.Select(i => new Notification { UserId = userId, IncidentId = incidentId, Type = i.Type, IsRead = i.IsRead, CreatedAt = DateTime.UtcNow.AddMinutes(-i.MinutesAgo) }).ToList();
            db.Notifications.AddRange(added);
            await db.SaveChangesAsync();
            return added.Select(n => n.Id).ToList();
        });

    private static async Task<string> BodyAsync(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    // ---------------- the list ----------------

    [Fact]
    public async Task The_list_shows_the_texts_of_every_type_newest_first_with_unread_lines_marked()
    {
        var (client, userId) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        await AddAsync(userId, incident.Id,
            (NotificationType.StatusChanged, false, 1), (NotificationType.NewMessage, false, 2), (NotificationType.Transferred, true, 3),
            (NotificationType.NewComment, true, 4), (NotificationType.SupportedIncidentSolved, true, 5));

        var html = await BodyAsync(await client.GetAsync("/Notifications"));

        Assert.Equal(5, Regex.Matches(html, "class=\"notif").Count);
        Assert.Equal(2, Regex.Matches(html, "class=\"notif unread\"").Count);
        Assert.Contains($"#{incident.Id}", html);
        Assert.Contains($"{incident.Id} numaralı", html.Replace("#", ""));
        Assert.Contains("durumu güncellendi", html);                  // StatusChanged
        Assert.Contains("yeni mesajınız var", html);                  // NewMessage
        Assert.Contains("başka bir kuruma aktarıldı", html);          // Transferred (citizen's text)
        Assert.Contains("yeni bir yorum yapıldı", html);              // NewComment
        Assert.Contains("Desteklediğiniz", html);                     // SupportedIncidentSolved
        Assert.True(html.IndexOf("durumu güncellendi", StringComparison.Ordinal) < html.IndexOf("yeni mesajınız var", StringComparison.Ordinal)); // newest first
        Assert.Contains("2 okunmamış", html);
        Assert.DoesNotContain("{id}", html);
        Assert.DoesNotContain("{cat}", html);
    }

    [Fact]
    public async Task The_texts_follow_the_language_of_the_page_including_the_category_and_the_status()
    {
        var (client, userId) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        await AddAsync(userId, incident.Id, (NotificationType.StatusChanged, false, 1), (NotificationType.NewMessage, false, 2));
        await HttpHelpers.PostFormAsync(client, "/Notifications", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/Notifications" });

        var html = await BodyAsync(await client.GetAsync("/Notifications"));

        Assert.Contains($"Your {incident.Category.NameEn} report #{incident.Id} was updated: ", html);
        Assert.Contains($"New message on report #{incident.Id}.", html);
        Assert.DoesNotContain("numaralı", html);
    }

    [Fact]
    public async Task The_list_shows_only_the_notifications_of_the_signed_in_user()
    {
        var (_, otherId) = await NewCitizenAsync();
        var (client, _) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        await AddAsync(otherId, incident.Id, (NotificationType.NewMessage, false, 1));

        var html = await BodyAsync(await client.GetAsync("/Notifications"));

        Assert.Equal(0, Regex.Matches(html, "class=\"notif").Count);
        Assert.Contains("Bildirim yok", html);
    }

    [Fact]
    public async Task Long_lists_are_split_into_pages()
    {
        var (client, userId) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        await AddAsync(userId, incident.Id, Enumerable.Range(1, NotificationsController.PageSize + 5).Select(i => (NotificationType.StatusChanged, true, i)).ToArray());

        var first = await BodyAsync(await client.GetAsync("/Notifications"));
        var second = await BodyAsync(await client.GetAsync("/Notifications?page=2"));
        var beyond = await BodyAsync(await client.GetAsync("/Notifications?page=99"));

        Assert.Equal(NotificationsController.PageSize, Regex.Matches(first, "class=\"notif").Count);
        Assert.Contains("rel=\"next\"", first);
        Assert.Equal(5, Regex.Matches(second, "class=\"notif").Count);
        Assert.Contains("rel=\"prev\"", second);
        Assert.Equal(5, Regex.Matches(beyond, "class=\"notif").Count); // past the end shows the last page
    }

    [Fact]
    public async Task Admins_and_institution_users_see_the_list_in_the_panel_layout_with_their_own_texts()
    {
        var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var html = await BodyAsync(await institution.GetAsync("/Notifications"));
        Assert.Contains("panel-head", html);
        Assert.DoesNotContain("{id}", html);

        var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        Assert.Contains("panel-head", await BodyAsync(await admin.GetAsync("/Notifications")));
    }

    [Fact]
    public async Task Only_signed_in_users_can_open_the_list()
        => Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().GetAsync("/Notifications")).StatusCode);

    // ---------------- opening and marking read ----------------

    [Fact]
    public async Task Opening_a_notification_marks_it_read_and_goes_to_the_incident_of_the_citizen()
    {
        var (client, userId) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        var ids = await AddAsync(userId, incident.Id, (NotificationType.StatusChanged, false, 1), (NotificationType.NewMessage, false, 2));

        var response = await client.GetAsync($"/Notifications/Open/{ids[0]}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Incidents/Details/{incident.Id}", HttpHelpers.RedirectPath(response));
        Assert.True(await factory.WithDbAsync(db => db.Notifications.Where(n => n.Id == ids[0]).Select(n => n.IsRead).SingleAsync()));
        Assert.False(await factory.WithDbAsync(db => db.Notifications.Where(n => n.Id == ids[1]).Select(n => n.IsRead).SingleAsync()));
        Assert.Contains("\"count\":1", await (await client.GetAsync("/Notifications/UnreadCount")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_supporter_is_sent_to_the_public_page_not_to_the_owners_page()
    {
        var (client, userId) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        var ids = await AddAsync(userId, incident.Id, (NotificationType.SupportedIncidentSolved, false, 1));

        var response = await client.GetAsync($"/Notifications/Open/{ids[0]}");

        Assert.Equal($"/Explore/Details/{incident.Id}", HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task Someone_elses_notification_cannot_be_opened_and_stays_unread()
    {
        var (_, ownerId) = await NewCitizenAsync();
        var (stranger, _) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        var ids = await AddAsync(ownerId, incident.Id, (NotificationType.NewMessage, false, 1));

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/Notifications/Open/{ids[0]}")).StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Notifications.Where(n => n.Id == ids[0]).Select(n => n.IsRead).SingleAsync()));
    }

    [Fact]
    public async Task Mark_all_read_clears_the_unread_lines_and_the_bell()
    {
        var (client, userId) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        await AddAsync(userId, incident.Id, (NotificationType.StatusChanged, false, 1), (NotificationType.NewMessage, false, 2));
        Assert.Contains("Tümünü okundu işaretle", await BodyAsync(await client.GetAsync("/Notifications")));

        var response = await HttpHelpers.PostFormAsync(client, "/Notifications", "/Notifications/MarkAllRead", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Notifications", HttpHelpers.RedirectPath(response));
        var html = await BodyAsync(await client.GetAsync("/Notifications"));
        Assert.Equal(0, Regex.Matches(html, "class=\"notif unread\"").Count);
        Assert.DoesNotContain("Tümünü okundu işaretle", html);   // the button disappears with nothing left to mark
        Assert.Contains("okundu olarak işaretlendi", html);      // the toast
        Assert.Contains("\"count\":0", await (await client.GetAsync("/Notifications/UnreadCount")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Mark_all_read_does_not_touch_other_users()
    {
        var (_, otherId) = await NewCitizenAsync();
        var (client, _) = await NewCitizenAsync();
        var incident = await AnIncidentAsync();
        var ids = await AddAsync(otherId, incident.Id, (NotificationType.NewMessage, false, 1));

        await HttpHelpers.PostFormAsync(client, "/Notifications", "/Notifications/MarkAllRead", []);

        Assert.False(await factory.WithDbAsync(db => db.Notifications.Where(n => n.Id == ids[0]).Select(n => n.IsRead).SingleAsync()));
    }
}
