using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>The notification list for every role, with a focus on institution staff (ticket-like "new request" notifications).</summary>
[Collection(IntegrationCollection.Name)]
public class NotificationPageTests(AppFactory factory)
{
    private Task AddNotificationsAsync(string userId, int incidentId, NotificationType type, int count = 1, bool read = false)
        => factory.WithDbAsync(async db =>
        {
            for (var i = 0; i < count; i++)
            {
                db.Notifications.Add(new Notification
                {
                    UserId = userId, IncidentId = incidentId, Type = type, IsRead = read, CreatedAt = DateTime.UtcNow.AddMinutes(-i)
                });
            }
            await db.SaveChangesAsync();
        });

    private Task<int> UnreadAsync(string userId) => factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead));

    [Fact]
    public async Task Visitors_are_sent_to_the_login_page()
    {
        var response = await factory.CreateBrowser().GetAsync("/Notifications");
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task Institution_staff_see_their_new_request_notifications_in_the_panel_layout()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var response = await client.GetAsync("/Notifications");
        var html = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("layout-panel", html);
        Assert.Contains("Kurumunuza yeni bir talep atandı:", html); // the helpdesk-like "new ticket" line
        Assert.Matches(@"Kurumunuza yeni bir talep atandı: [^<#]+ #\d+", html); // category and request number are in the text
        Assert.Contains("class=\"notif unread\"", html);
        Assert.Contains("unread-dot", html);
        Assert.Contains("/Notifications/Open/", html);
        Assert.Contains("Tümünü okundu işaretle", html);
    }

    [Fact]
    public async Task The_text_depends_on_the_role_of_the_reader()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var userB = await scope.AddInstitutionUserAsync(b.Id, "userb");
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.UnderReview, suffix: "Roles");
        var unassigned = await scope.AddIncidentAsync(null, IncidentStatus.New, suffix: "Unassigned");
        var citizenId = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync());
        var adminId = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.AdminEmail).Select(u => u.Id).SingleAsync());

        // A transfers the request to B through the real service: B's staff and the citizen are notified
        using (var provider = factory.Services.CreateScope())
        {
            var result = await provider.ServiceProvider.GetRequiredService<IncidentManagementService>()
                .TransferAsync(incident.Id, a.Id, userA.Id, b.Id, "Yanlış kurum");
            Assert.True(result.Succeeded);
        }
        await AddNotificationsAsync(adminId, unassigned.Id, NotificationType.IncidentAssigned);
        await AddNotificationsAsync(citizenId, incident.Id, NotificationType.NewMessage);

        using var staffB = await HttpHelpers.SignedInClientAsync(factory, userB.Email!, AdminTestScope.UserPassword);
        var staffText = await AdminHttp.TextAsync(await staffB.GetAsync("/Notifications"));
        Assert.Contains($"Kurumunuza aktarılan bir talep var: Çöp ve Atık #{incident.Id}", staffText);
        Assert.DoesNotContain("sorununuz başka bir kuruma aktarıldı", staffText);

        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var citizenText = await AdminHttp.TextAsync(await citizen.GetAsync("/Notifications"));
        Assert.Contains($"#{incident.Id} numaralı sorununuz başka bir kuruma aktarıldı.", citizenText);
        Assert.Contains($"#{incident.Id} numaralı sorun için yeni mesajınız var.", citizenText);
        Assert.Contains("layout-site", citizenText); // the citizen keeps the public layout
        Assert.DoesNotContain("layout-panel", citizenText);

        using var admin = await AdminHttp.AdminAsync(factory);
        var adminText = await AdminHttp.TextAsync(await admin.GetAsync("/Notifications"));
        Assert.Contains($"Kuruma atanamayan yeni sorun: Çöp ve Atık #{unassigned.Id}", adminText);
    }

    [Fact]
    public async Task Opening_a_notification_of_a_request_that_was_transferred_away_explains_it_instead_of_a_404()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Gone");
        await AddNotificationsAsync(userA.Id, incident.Id, NotificationType.IncidentAssigned);
        var notificationId = await factory.WithDbAsync(db => db.Notifications.Where(n => n.UserId == userA.Id).Select(n => n.Id).SingleAsync());
        await factory.WithDbAsync(db => db.Incidents.Where(i => i.Id == incident.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.InstitutionId, b.Id)));
        using var client = await HttpHelpers.SignedInClientAsync(factory, userA.Email!, AdminTestScope.UserPassword);

        var open = await client.GetAsync($"/Notifications/Open/{notificationId}");

        Assert.Equal(HttpStatusCode.Redirect, open.StatusCode);
        Assert.Equal("/Notifications", HttpHelpers.RedirectPath(open));
        var page = await AdminHttp.TextAsync(await client.GetAsync("/Notifications"));
        Assert.Contains("Bu kayda artık erişiminiz yok.", page);
        Assert.Equal(0, await UnreadAsync(userA.Id)); // it still counts as read
    }

    [Fact]
    public async Task Opening_a_notification_of_an_own_request_goes_to_its_details()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Mine");
        await AddNotificationsAsync(userA.Id, incident.Id, NotificationType.IncidentAssigned);
        var id = await factory.WithDbAsync(db => db.Notifications.Where(n => n.UserId == userA.Id).Select(n => n.Id).SingleAsync());
        using var client = await HttpHelpers.SignedInClientAsync(factory, userA.Email!, AdminTestScope.UserPassword);

        var open = await client.GetAsync($"/Notifications/Open/{id}");

        Assert.Equal($"/Institution/Incidents/Details/{incident.Id}", HttpHelpers.RedirectPath(open));
        Assert.Equal(0, await UnreadAsync(userA.Id));
    }

    [Fact]
    public async Task Mark_all_read_only_touches_the_own_notifications()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var colleague = await scope.AddInstitutionUserAsync(a.Id, "colleague");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Shared");
        await AddNotificationsAsync(userA.Id, incident.Id, NotificationType.IncidentAssigned, 3);
        await AddNotificationsAsync(colleague.Id, incident.Id, NotificationType.IncidentAssigned, 2);
        using var client = await HttpHelpers.SignedInClientAsync(factory, userA.Email!, AdminTestScope.UserPassword);

        var response = await HttpHelpers.PostFormAsync(client, "/Notifications", "/Notifications/MarkAllRead", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(0, await UnreadAsync(userA.Id));
        Assert.Equal(2, await UnreadAsync(colleague.Id)); // a colleague's notifications stay unread
        var page = await AdminHttp.TextAsync(await client.GetAsync("/Notifications"));
        Assert.Contains("Tüm bildirimler okundu olarak işaretlendi.", page);
        Assert.DoesNotContain("Tümünü okundu işaretle", page); // nothing left to mark
    }

    [Fact]
    public async Task The_list_is_paged_by_twenty_newest_first()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Many");
        await AddNotificationsAsync(userA.Id, incident.Id, NotificationType.IncidentAssigned, 25);
        using var client = await HttpHelpers.SignedInClientAsync(factory, userA.Email!, AdminTestScope.UserPassword);

        Assert.Contains("25 kayıttan 1–20 arası gösteriliyor", await AdminHttp.TextAsync(await client.GetAsync("/Notifications")));
        Assert.Contains("25 kayıttan 21–25 arası gösteriliyor", await AdminHttp.TextAsync(await client.GetAsync("/Notifications?page=2")));
        Assert.Contains("25 kayıttan 21–25 arası gösteriliyor", await AdminHttp.TextAsync(await client.GetAsync("/Notifications?page=99")));
        Assert.Contains("25 kayıttan 1–20 arası gösteriliyor", await AdminHttp.TextAsync(await client.GetAsync("/Notifications?page=-3")));
    }

    [Fact]
    public async Task A_user_without_notifications_sees_the_empty_state()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        using var client = await HttpHelpers.SignedInClientAsync(factory, userA.Email!, AdminTestScope.UserPassword);

        var response = await client.GetAsync("/Notifications");
        var html = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Bildirim yok", html);
        Assert.DoesNotContain("Tümünü okundu işaretle", html);
    }

    [Fact]
    public async Task A_notification_of_a_deleted_incident_is_gone_with_it_and_the_list_still_works()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Deleted");
        await AddNotificationsAsync(userA.Id, incident.Id, NotificationType.IncidentAssigned);
        await factory.WithDbAsync(db => db.Incidents.Where(i => i.Id == incident.Id).ExecuteDeleteAsync());
        using var client = await HttpHelpers.SignedInClientAsync(factory, userA.Email!, AdminTestScope.UserPassword);

        Assert.Equal(0, await UnreadAsync(userA.Id));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Notifications")).StatusCode);
    }
}
