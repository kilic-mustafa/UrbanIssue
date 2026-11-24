using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>The landing page: platform counters and the phone mock-up (PROJECT_PLAN 8.3). Incidents added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class HomePageTests(AppFactory factory) : IAsyncLifetime
{
    private readonly List<int> _created = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_created.Count == 0) return;
        await factory.WithDbAsync(async db =>
        {
            db.Incidents.RemoveRange(await db.Incidents.Where(i => _created.Contains(i.Id)).ToListAsync());
            await db.SaveChangesAsync();
        });
    }

    private static async Task<string> HomeAsync(HttpClient client) => await (await client.GetAsync("/")).Content.ReadAsStringAsync();

    [Fact]
    public async Task The_counters_show_the_real_numbers()
    {
        var (total, solved, institutions) = await factory.WithDbAsync(async db =>
            (await db.Incidents.CountAsync(), await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Solved), await db.Institutions.CountAsync(i => i.IsActive)));

        var html = await HomeAsync(factory.CreateBrowser());

        Assert.Contains($"<div class=\"val\">{total}</div>", html);
        Assert.Contains($"<div class=\"val\" style=\"color:var(--ui-mint-ink)\">{solved}</div>", html);
        Assert.Contains($"<div class=\"val\">{institutions}</div>", html);
    }

    [Fact]
    public async Task The_phone_always_shows_the_same_example_the_first_solved_public_incident_with_both_photos()
    {
        var expected = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Photos)
            .Where(i => i.IsPublic && i.Status == IncidentStatus.Solved && i.Photos.Any(p => p.Type == PhotoType.Before) && i.Photos.Any(p => p.Type == PhotoType.After))
            .OrderBy(i => i.Id).FirstAsync());

        var html = await HomeAsync(factory.CreateBrowser());

        Assert.Contains("class=\"phone\"", html);
        Assert.Contains("chip-message", html);   // the yellow institution-message card, above the other two
        Assert.True(html.IndexOf("chip-message", StringComparison.Ordinal) < html.IndexOf("chip-routed", StringComparison.Ordinal));
        Assert.Contains("Yeni mesaj", html);
        Assert.Contains($"#{expected.Id} ·", html);
        Assert.Contains(expected.Photos.First(p => p.Type == PhotoType.After).FilePath, html);
        Assert.Contains(expected.Photos.First(p => p.Type == PhotoType.Before).FilePath, html);
    }

    [Fact]
    public async Task A_private_solved_incident_never_appears_on_the_landing_page()
    {
        const string beforePath = "uploads/test/private-before.jpg", afterPath = "uploads/test/private-after.jpg";
        var id = await factory.WithDbAsync(async db =>
        {
            var owner = await db.Users.SingleAsync(u => u.Email == AppFactory.CitizenEmail);
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            var category = await db.Categories.OrderBy(c => c.SortOrder).FirstAsync();
            var incident = new Incident
            {
                CitizenId = owner.Id, CategoryId = category.Id, CityId = district.CityId, DistrictId = district.Id, Description = "private solved", Address = "x",
                Latitude = 38.45, Longitude = 27.95, IsPublic = false, Status = IncidentStatus.Solved, SolvedAt = DateTime.UtcNow.AddMinutes(1),
                Photos = [new IncidentPhoto { FilePath = beforePath, Type = PhotoType.Before }, new IncidentPhoto { FilePath = afterPath, Type = PhotoType.After }]
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            return incident.Id;
        });
        _created.Add(id);

        var html = await HomeAsync(factory.CreateBrowser());

        Assert.DoesNotContain(afterPath, html);
        Assert.DoesNotContain(beforePath, html);
        Assert.DoesNotContain($"#{id} ·", html);
    }

    [Fact]
    public async Task The_landing_page_is_open_to_everyone_and_shows_no_citizen_details()
    {
        var response = await factory.CreateBrowser().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("elif@example.com", html);
        Assert.DoesNotContain("Elif Yılmaz", html);
    }
}
