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
        var follow = await HttpHelpers.PostFormAsync(citizen, "/", "/Announcements/Follow", new() { ["district"] = districts[0].ToString() });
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
        Assert.Contains(title, await citizen.GetStringAsync("/"));
        Assert.Contains("Street closed", await citizen.GetStringAsync("/Announcements/Details/" + id));
        var withdraw = await HttpHelpers.PostFormAsync(staff, page, page + "/Withdraw/" + id, new());
        Assert.Equal(HttpStatusCode.Redirect, withdraw.StatusCode);
        Assert.DoesNotContain("Street closed", await citizen.GetStringAsync("/Announcements/Details/" + id));
        await HttpHelpers.PostFormAsync(citizen, "/", "/Announcements/Follow", new() { ["district"] = "" });
        await factory.WithDbAsync(async db =>
        {
            await db.Notifications.Where(n => n.Announcement!.Title == title).ExecuteDeleteAsync();
            await db.Announcements.Where(a => a.Title == title).ExecuteDeleteAsync();
        });
    }

    [Fact]
    public async Task Archive_filters_by_number_and_restricts_institution_access()
    {
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var other = await factory.WithDbAsync(async db =>
        {
            var mine = await db.Users.Where(u => u.Email == AppFactory.InstitutionEmail).Select(u => u.InstitutionId).SingleAsync();
            return await db.Incidents.Where(i => i.InstitutionId != mine).Select(i => i.Id).FirstAsync();
        });
        Assert.DoesNotContain("/Incidents/Details/" + other, await staff.GetStringAsync("/Archive?q=" + other));
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.GetAsync("/Archive?year=9999")).StatusCode);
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
