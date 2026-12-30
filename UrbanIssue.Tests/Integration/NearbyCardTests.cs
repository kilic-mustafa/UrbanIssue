using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.ViewModels.Incidents;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class NearbyCardTests(AppFactory factory)
{
    [Fact]
    public void A_line_break_counts_as_one_character_of_the_description()
    {
        var model = new CreateIncidentViewModel { Description = new string('a', 998) + "\r\nb" };
        Assert.Equal(1000, model.Description!.Length);
    }

    [Fact]
    public async Task The_nearby_answer_carries_everything_a_card_shows()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var model = await db.Incidents.AsNoTracking().FirstAsync();
        var report = new Incident
        {
            CitizenId = model.CitizenId, CategoryId = model.CategoryId, CityId = model.CityId, DistrictId = model.DistrictId,
            Description = new string('x', 300), Address = "x", Latitude = 39.50, Longitude = 28.50, IsPublic = true
        };
        db.Incidents.Add(report);
        await db.SaveChangesAsync();
        try
        {
            using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
            var response = await HttpHelpers.PostJsonAsync(admin, "/Explore", "/Nearby/Check", new { latitude = 39.50, longitude = 28.50, accuracy = 10 });

            var card = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList());
            Assert.Equal(report.Id, card.GetProperty("id").GetInt32());
            Assert.Equal(141, card.GetProperty("description").GetString()!.Length);
            foreach (var name in new[] { "city", "statusLabel", "statusIcon", "time" })
                Assert.False(string.IsNullOrEmpty(card.GetProperty(name).GetString()));
            Assert.Equal(0, card.GetProperty("supports").GetInt32());
        }
        finally
        {
            await db.Incidents.Where(i => i.Id == report.Id).ExecuteDeleteAsync();
        }
    }
}
