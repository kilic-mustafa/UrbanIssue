using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Controllers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class ReviewFixTests(AppFactory factory)
{
    [Fact]
    public async Task A_refused_announcement_keeps_the_typed_text_and_says_what_is_missing()
    {
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var response = await HttpHelpers.PostFormAsync(staff, "/Institution/Announcements", "/Institution/Announcements/Publish",
            new() { ["title"] = "typed-title", ["body"] = "typed-body", ["titleEn"] = "only-the-title", ["hours"] = "48" });
        var page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        foreach (var kept in new[] { "typed-title", "typed-body", "only-the-title", "value=\"48\"" }) Assert.Contains(kept, page);
        Assert.Contains("hem başlığı hem metni", page);
    }

    [Fact]
    public async Task A_transferred_report_counts_from_the_day_it_reached_the_institution()
    {
        await factory.WithDbAsync(async db =>
        {
            var model = await db.Incidents.AsNoTracking().FirstAsync();
            var ids = await db.Institutions.OrderBy(i => i.Id).Select(i => i.Id).Take(2).ToListAsync();
            var user = model.CitizenId;
            var lone = new Institution { Name = "Response time test", IsActive = true, CreatedAt = DateTime.UtcNow };
            db.Institutions.Add(lone);
            await db.SaveChangesAsync();
            var now = DateTime.UtcNow;
            var incident = new Incident
            {
                CitizenId = user, CategoryId = model.CategoryId, CityId = model.CityId, DistrictId = model.DistrictId,
                InstitutionId = lone.Id, Description = "transfer timing", Address = "x", IsPublic = true,
                Status = IncidentStatus.Solved, CreatedAt = now.AddDays(-20), UpdatedAt = now, SolvedAt = now.AddDays(-1)
            };
            incident.History.Add(new IncidentHistory
            {
                Type = HistoryType.Transferred, FromInstitutionId = ids[0], ToInstitutionId = lone.Id, UserId = user, CreatedAt = now.AddDays(-3)
            });
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            try
            {
                var result = await CityService.ResolutionQuery(db, now, lone.Id).SingleAsync();
                Assert.InRange(result.Hours, 47.9, 48.1);
            }
            finally
            {
                db.Incidents.Remove(incident);
                await db.SaveChangesAsync();
                db.Institutions.Remove(lone);
                await db.SaveChangesAsync();
            }
            return 0;
        });
    }

    [Fact]
    public async Task Old_assistant_conversations_are_deleted()
    {
        await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.Where(u => u.Email == AppFactory.AdminEmail).Select(u => u.Id).SingleAsync();
            var now = DateTime.UtcNow;
            db.AssistantTurns.Add(new AssistantTurn { UserId = user, Question = "old", Reply = "r", CreatedAt = now.AddDays(-91) });
            db.AssistantTurns.Add(new AssistantTurn { UserId = user, Question = "recent", Reply = "r", CreatedAt = now.AddDays(-89) });
            await db.SaveChangesAsync();

            await AssistantCleanup.DeleteOldAsync(db, now, CancellationToken.None);

            Assert.Equal(["recent"], await db.AssistantTurns.Where(t => t.UserId == user).Select(t => t.Question).ToListAsync());
            await db.AssistantTurns.Where(t => t.UserId == user).ExecuteDeleteAsync();
            return 0;
        });
    }

    [Fact]
    public async Task A_visitor_who_asks_too_often_is_asked_to_wait()
    {
        // a factory of its own, so that the other tests do not share the counter
        await using var separate = factory.WithWebHostBuilder(_ => { });
        using var visitor = separate.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i <= GuestAssistantController.RequestsPerMinute; i++)
        {
            var response = await HttpHelpers.PostFormAsync(visitor, "/", "/GuestAssistant/Ask", new() { ["question"] = "merhaba" });
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task A_citizen_uploads_and_removes_a_profile_picture()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, "mert@example.com", AppFactory.DemoPassword);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0, 0, 0, 0];

        await AdminHttp.PostMultipartAsync(citizen, "/Settings", "/Settings/Photo", new(), ("photo", "me.png", "image/png", png));
        var page = await citizen.GetStringAsync("/Settings");
        var path = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == "mert@example.com").Select(u => u.PhotoPath).SingleAsync());

        Assert.StartsWith("uploads/avatars/", path);
        Assert.Contains(path!, page);

        await HttpHelpers.PostFormAsync(citizen, "/Settings", "/Settings/RemovePhoto", new());
        Assert.Null(await factory.WithDbAsync(db => db.Users.Where(u => u.Email == "mert@example.com").Select(u => u.PhotoPath).SingleAsync()));
    }

    [Fact]
    public async Task The_home_page_shows_every_institution_and_never_a_flat_hundred_percent()
    {
        using var visitor = factory.CreateClient();

        var home = WebUtility.HtmlDecode(await visitor.GetStringAsync("/"));

        Assert.Contains("Karayolları Manisa Şube Şefliği", home);
        Assert.DoesNotContain("%100", home);
    }

    [Fact]
    public async Task Settings_is_a_profile_tab_and_the_account_menu_reaches_all_three()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, "mert@example.com", AppFactory.DemoPassword);

        var settings = WebUtility.HtmlDecode(await citizen.GetStringAsync("/Settings"));
        var profile = await citizen.GetStringAsync("/Profile");

        Assert.Contains("profile-tabs", settings);
        Assert.DoesNotContain("id=\"nearby\"", settings);
        Assert.Contains("Herhangi bir ilçe seçilmedi", settings);
        Assert.Contains("data-assistant-hide", settings);
        foreach (var href in new[] { "href=\"/Profile\"", "href=\"/Profile/ChangePassword\"", "href=\"/Settings\"" }) Assert.Contains(href, profile);
    }
}
