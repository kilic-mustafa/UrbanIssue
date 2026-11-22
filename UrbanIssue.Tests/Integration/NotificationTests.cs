using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class NotificationTests(AppFactory factory)
{
    private static async Task<int> ReadCountAsync(HttpClient client)
    {
        var response = await client.GetAsync("/Notifications/UnreadCount");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("count").GetInt32();
    }

    [Fact]
    public async Task The_unread_counter_needs_a_sign_in()
    {
        var response = await factory.CreateBrowser().GetAsync("/Notifications/UnreadCount");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task The_unread_counter_counts_the_unread_sample_notifications_of_the_user()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        // the seed gives 3 (1031 status, 1042 message, 1042 status), but other tests open some of them and add their own to the shared
        // database, so make sure there is at least one unread notification and compare with what the database holds
        var added = await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == AppFactory.CitizenEmail);
            var notification = new Notification { UserId = user.Id, Type = NotificationType.StatusChanged };
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
            return notification.Id;
        });
        try
        {
            var unread = await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.User.Email == AppFactory.CitizenEmail && !n.IsRead));
            Assert.True(unread >= 1);
            Assert.Equal(unread, await ReadCountAsync(citizen));
        }
        finally
        {
            await factory.WithDbAsync(db => db.Notifications.Where(n => n.Id == added).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task The_layout_has_a_bell_that_reads_the_counter()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var html = await (await citizen.GetAsync("/Profile")).Content.ReadAsStringAsync();

        Assert.Contains("data-unread-url=\"/Notifications/UnreadCount\"", html);
        Assert.Contains("data-bell-count", html);
        Assert.Contains("/js/notifications.js", html);

        var guest = await (await factory.CreateBrowser().GetAsync("/")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("data-unread-url=\"/", guest);
    }

    [Fact]
    public async Task Opening_a_notification_marks_it_read_and_goes_to_the_page_of_the_role()
    {
        var (id, incidentId) = await factory.WithDbAsync(async db =>
        {
            var n = await db.Notifications.Where(n => n.User.Email == AppFactory.InstitutionEmail && !n.IsRead).OrderBy(n => n.Id).FirstAsync();
            return (n.Id, n.IncidentId!.Value);
        });

        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var before = await ReadCountAsync(client);

        var response = await client.GetAsync($"/Notifications/Open/{id}");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Institution/Incidents/Details/{incidentId}", HttpHelpers.RedirectPath(response));
        Assert.Equal(before - 1, await ReadCountAsync(client));
    }

    [Fact]
    public async Task A_supporter_notification_opens_the_public_page_of_the_incident()
    {
        // the supporter is not the owner of the incident, so the owner's page (/Incidents/Details) would be a 404
        var (notificationId, incidentId) = await factory.WithDbAsync(async db =>
        {
            var supporter = await db.Users.SingleAsync(u => u.Email == AppFactory.CitizenEmail);
            var incident = await db.Incidents.Where(i => i.CitizenId != supporter.Id).OrderBy(i => i.Id).FirstAsync();
            var notification = new Notification { UserId = supporter.Id, IncidentId = incident.Id, Type = NotificationType.SupportedIncidentSolved };
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
            return (notification.Id, incident.Id);
        });

        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var response = await client.GetAsync($"/Notifications/Open/{notificationId}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Explore/Details/{incidentId}", HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task Someone_elses_notification_cannot_be_opened()
    {
        var id = await factory.WithDbAsync(db => db.Notifications.Where(n => n.User.Email == AppFactory.InstitutionEmail).Select(n => n.Id).FirstAsync());

        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        Assert.Equal(HttpStatusCode.NotFound, (await citizen.GetAsync($"/Notifications/Open/{id}")).StatusCode);
    }

    [Fact]
    public async Task Mark_all_read_clears_the_counter_of_the_user_only()
    {
        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        var response = await HttpHelpers.PostFormAsync(admin, "/Profile", "/Notifications/MarkAllRead", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(0, await ReadCountAsync(admin));

        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        // other tests add notifications to the shared database, so compare with what the database holds
        var unread = await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.User.Email == AppFactory.CitizenEmail && !n.IsRead));
        Assert.True(unread > 0);
        Assert.Equal(unread, await ReadCountAsync(citizen));
    }

    // ---------------- NotificationService ----------------

    private async Task<(string Citizen, string Clerk)> UserIdsAsync()
        => await factory.WithDbAsync(async db => (
            (await db.Users.SingleAsync(u => u.Email == AppFactory.CitizenEmail)).Id,
            (await db.Users.SingleAsync(u => u.Email == AppFactory.InstitutionEmail)).Id));

    [Fact]
    public async Task Add_creates_one_row_per_recipient_and_skips_duplicates_and_the_actor()
    {
        var (citizenId, clerkId) = await UserIdsAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
        var incident = await db.Incidents.OrderBy(i => i.Id).FirstAsync();

        var created = service.Add([citizenId, clerkId, citizenId], NotificationType.NewMessage, incident, excludeUserId: clerkId);
        await db.SaveChangesAsync();

        try
        {
            var notification = Assert.Single(created);
            Assert.Equal(citizenId, notification.UserId);
            Assert.Equal(incident.Id, notification.IncidentId);
            Assert.False(notification.IsRead);
            Assert.True(notification.Id > 0);
        }
        finally
        {
            // the row sits on a seeded incident of a demo user: remove it so the seed counts (SeederTests) stay exact in any test order
            db.Notifications.RemoveRange(created);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Unread_count_and_marking_read_follow_the_owner()
    {
        var (citizenId, clerkId) = await UserIdsAsync();
        int notificationId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>();
            var incident = await db.Incidents.OrderBy(i => i.Id).FirstAsync();
            var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
            // a private user for this test, so other tests keep their counts
            var user = new ApplicationUser { UserName = $"n-{Guid.NewGuid():N}@example.com", Email = $"n-{Guid.NewGuid():N}@example.com", FullName = "Counter Test" };
            Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user, "Pass1234a")).Succeeded);

            var created = service.Add([user.Id, user.Id], NotificationType.StatusChanged, incident);
            service.Add([user.Id], NotificationType.NewComment, incident);
            await db.SaveChangesAsync();
            notificationId = created[0].Id;

            Assert.Equal(2, await service.GetUnreadCountAsync(user.Id));

            // the wrong owner cannot mark it
            Assert.Null(await service.MarkReadAsync(notificationId, clerkId));
            Assert.Equal(2, await service.GetUnreadCountAsync(user.Id));

            var marked = await service.MarkReadAsync(notificationId, user.Id);
            Assert.NotNull(marked);
            Assert.True(marked.IsRead);
            Assert.Equal(1, await service.GetUnreadCountAsync(user.Id));

            Assert.Equal(1, await service.MarkAllReadAsync(user.Id));
            Assert.Equal(0, await service.GetUnreadCountAsync(user.Id));

            var listed = await service.ListAsync(user.Id);
            Assert.Equal(2, listed.Count);
            Assert.All(listed, n => Assert.NotNull(n.Incident?.Category));
            Assert.True(listed[0].CreatedAt >= listed[1].CreatedAt);
            _ = citizenId;
        }
    }

    [Fact]
    public async Task Recipients_are_the_active_users_of_an_institution_and_the_admins()
    {
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
        var (_, clerkId) = await UserIdsAsync();
        var institutionId = await factory.WithDbAsync(async db => (await db.Users.SingleAsync(u => u.Id == clerkId)).InstitutionId!.Value);

        Assert.Equal([clerkId], await service.GetInstitutionUserIdsAsync(institutionId));
        Assert.Empty(await service.GetInstitutionUserIdsAsync(-1));

        var admins = await service.GetAdminUserIdsAsync();
        var adminId = await factory.WithDbAsync(async db => (await db.Users.SingleAsync(u => u.Email == AppFactory.AdminEmail)).Id);
        Assert.Equal([adminId], admins);
    }
}
