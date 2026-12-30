using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class CityTests(AppFactory factory)
{
    [Fact]
    public async Task District_alert_is_delivered_once_and_withdrawal_hides_the_body()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var districts = await factory.WithDbAsync(db => db.Districts.OrderBy(d => d.Id).Select(d => d.Id).Take(2).ToListAsync());
        var title = Guid.NewGuid().ToString("N");
        const string page = "/Institution/Announcements";
        var follow = await HttpHelpers.PostFormAsync(citizen, "/", "/Settings/Follow", new() { ["district"] = districts[0].ToString() });
        Assert.Equal(HttpStatusCode.Redirect, follow.StatusCode);
        foreach (var district in districts)
        {
            var result = await HttpHelpers.PostFormAsync(staff, page, page + "/Publish", new()
            {
                ["title"] = title, ["body"] = "Street closed", ["district"] = district.ToString(), ["hours"] = "24"
            });
            Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        }
        var received = await factory.WithDbAsync(db => db.Notifications
            .Where(n => n.User.Email == AppFactory.CitizenEmail && n.Type == NotificationType.Announcement &&
                n.Announcement!.Title == title).Select(n => n.AnnouncementId).ToListAsync());
        var id = Assert.Single(received);
        Assert.Contains(title, await citizen.GetStringAsync("/Announcements"));
        Assert.Contains("Street closed", await citizen.GetStringAsync("/Announcements/Details/" + id));
        var withdraw = await HttpHelpers.PostFormAsync(staff, page, page + "/Withdraw/" + id, new());
        Assert.Equal(HttpStatusCode.Redirect, withdraw.StatusCode);
        Assert.DoesNotContain("Street closed", await citizen.GetStringAsync("/Announcements/Details/" + id));
        await HttpHelpers.PostFormAsync(citizen, "/", "/Settings/Follow", new() { ["district"] = "" });
        await factory.WithDbAsync(async db =>
        {
            await db.Notifications.Where(n => n.Announcement!.Title == title).ExecuteDeleteAsync();
            await db.Announcements.Where(a => a.Title == title).ExecuteDeleteAsync();
        });
    }

    [Fact]
    public async Task The_request_list_is_searched_by_number_or_words_and_stays_inside_the_institution()
    {
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var (mine, other) = await factory.WithDbAsync(async db =>
        {
            var institution = await db.Users.Where(u => u.Email == AppFactory.InstitutionEmail).Select(u => u.InstitutionId).SingleAsync();
            var open = db.Incidents.Where(i => i.Status == IncidentStatus.New || i.Status == IncidentStatus.InProgress);
            return (await open.Where(i => i.InstitutionId == institution).Select(i => new { i.Id, i.Address }).FirstAsync(),
                await open.Where(i => i.InstitutionId != institution).Select(i => i.Id).FirstAsync());
        });
        string Link(int id) => $"/Institution/Incidents/Details/{id}\"";

        Assert.Contains(Link(mine.Id), await staff.GetStringAsync("/Institution/Incidents?q=%23" + mine.Id));
        Assert.Contains(Link(mine.Id), await staff.GetStringAsync("/Institution/Incidents?q=" + Uri.EscapeDataString(mine.Address)));
        Assert.DoesNotContain(Link(other), await staff.GetStringAsync("/Institution/Incidents?q=" + other));
        Assert.DoesNotContain("/Incidents/Details/", await staff.GetStringAsync("/Institution/Incidents?q=zzzqqqxxx"));
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync("/Archive")).StatusCode);
    }

    [Fact]
    public async Task The_admin_list_filters_by_words_and_dates()
    {
        using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
        var id = await factory.WithDbAsync(db => db.Incidents.Where(i => i.Status == IncidentStatus.New).Select(i => i.Id).FirstAsync());
        var link = $"/Admin/Incidents/Details/{id}\"";

        Assert.Contains(link, await admin.GetStringAsync("/Admin/Incidents?q=" + id));
        Assert.DoesNotContain(link, await admin.GetStringAsync($"/Admin/Incidents?q={id}&to=2000-01-01"));
        var page = await admin.GetStringAsync("/Admin/Incidents?q=abc&from=2000-01-01&to=not-a-date");
        Assert.Contains("name=\"q\" value=\"abc\"", page);
        Assert.Contains("name=\"from\" value=\"2000-01-01\"", page);
        Assert.DoesNotContain("name=\"to\" value=\"not-a-date\"", page);       // a value that is not a date never reaches the field
    }

    [Fact]
    public async Task Only_a_shared_comment_appears_on_the_home_page()
    {
        var (shared, kept) = await factory.WithDbAsync(async db =>
        {
            var rated = await db.Incidents.Where(i => i.IsPublic && i.Status == IncidentStatus.Solved && i.Rating >= 4 && i.InstitutionId != null)
                .OrderBy(i => i.Id).Take(2).ToListAsync();
            rated[0].FeedbackComment = "shared-comment-" + rated[0].Id;
            rated[0].FeedbackShared = true;
            rated[0].FeedbackAt = DateTime.UtcNow;
            rated[1].FeedbackComment = "private-comment-" + rated[1].Id;
            rated[1].FeedbackShared = false;
            rated[1].FeedbackAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return (rated[0].FeedbackComment, rated[1].FeedbackComment);
        });
        using var visitor = factory.CreateClient();

        var home = await visitor.GetStringAsync("/");

        Assert.Contains(shared!, home);
        Assert.DoesNotContain(kept!, home);
        Assert.Contains("id=\"happy\"", home);
    }

    [Fact]
    public async Task Citizen_can_ask_for_a_category_but_cannot_publish()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var answer = await HttpHelpers.PostFormAsync(client, "/", "/Assistant/Ask", new() { ["question"] = "street light" });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.DoesNotContain("\"categoryId\":null", await answer.Content.ReadAsStringAsync());
        Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync("/Institution/Announcements")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await HttpHelpers.PostFormAsync(client, "/", "/Assistant/Ask",
            new() { ["question"] = new string('a', 501) })).StatusCode);
    }
}
