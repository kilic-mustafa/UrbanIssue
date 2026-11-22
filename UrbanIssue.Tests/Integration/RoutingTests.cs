using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>Routing of a report to an institution (PROJECT_PLAN 6.2) on the seeded rules, and the Lookup endpoints that expose it.</summary>
[Collection(IntegrationCollection.Name)]
public class RoutingTests(AppFactory factory)
{
    // seeded categories are found by their sort order: 3 roads, 4 pavement, 9 abandoned vehicle, 10 noise
    private const int Roads = 3, Pavement = 4, AbandonedVehicle = 9, Noise = 10;

    private async Task<(int City, int Yunusemre, int Sehzadeler, int Turgutlu)> PlaceIdsAsync()
        => await factory.WithDbAsync(async db => (
            (await db.Cities.SingleAsync()).Id,
            (await db.Districts.SingleAsync(d => d.Name == "Yunusemre")).Id,
            (await db.Districts.SingleAsync(d => d.Name == "Şehzadeler")).Id,
            (await db.Districts.SingleAsync(d => d.Name == "Turgutlu")).Id));

    private async Task<int> CategoryIdAsync(int sortOrder)
        => await factory.WithDbAsync(db => db.Categories.Where(c => c.SortOrder == sortOrder).Select(c => c.Id).SingleAsync());

    private async Task<RoutingResult> ResolveAsync(int sortOrder, int city, int? district, RoadClass? road)
    {
        var category = await CategoryIdAsync(sortOrder);
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RoutingService>().ResolveAsync(category, city, district, road);
    }

    // ---------------- the plan's examples (6.2) ----------------

    [Fact]
    public async Task A_pothole_on_a_side_street_goes_to_the_district_municipality()
    {
        var p = await PlaceIdsAsync();
        var yunusemre = await ResolveAsync(Roads, p.City, p.Yunusemre, RoadClass.Local);
        var sehzadeler = await ResolveAsync(Roads, p.City, p.Sehzadeler, RoadClass.Local);

        Assert.Equal("Yunusemre Belediyesi", yunusemre.InstitutionName);
        Assert.Equal("Şehzadeler Belediyesi", sehzadeler.InstitutionName);
        Assert.Equal(RoutingSource.Rule, yunusemre.Source);
    }

    [Fact]
    public async Task A_pothole_on_a_main_street_goes_to_the_metropolitan_municipality()
    {
        var p = await PlaceIdsAsync();
        var result = await ResolveAsync(Roads, p.City, p.Yunusemre, RoadClass.Main);
        Assert.Equal("Manisa Büyükşehir Belediyesi", result.InstitutionName);
        Assert.Equal(RoutingSource.Rule, result.Source);
    }

    [Fact]
    public async Task A_pothole_on_a_state_road_goes_to_the_highways_office_in_every_district()
    {
        var p = await PlaceIdsAsync();
        foreach (var district in new[] { p.Yunusemre, p.Sehzadeler, p.Turgutlu })
            Assert.Equal("Karayolları Manisa Şube Şefliği", (await ResolveAsync(Roads, p.City, district, RoadClass.State)).InstitutionName);
    }

    [Fact]
    public async Task An_unknown_road_type_only_uses_the_general_rules()
    {
        var p = await PlaceIdsAsync();
        // Yunusemre has a rule for side streets only; without a road type the city rule applies
        Assert.Equal("Manisa Büyükşehir Belediyesi", (await ResolveAsync(Roads, p.City, p.Yunusemre, null)).InstitutionName);
    }

    [Fact]
    public async Task A_district_rule_for_side_streets_does_not_apply_to_main_streets()
    {
        var p = await PlaceIdsAsync();
        // the district municipalities of the demo data (only the central districts have one) have a rule for their side streets only
        Assert.Equal("Yunusemre Belediyesi", (await ResolveAsync(Roads, p.City, p.Yunusemre, RoadClass.Local)).InstitutionName);
        Assert.Equal("Manisa Büyükşehir Belediyesi", (await ResolveAsync(Roads, p.City, p.Yunusemre, RoadClass.Main)).InstitutionName);
    }

    [Fact]
    public async Task The_road_type_rule_beats_the_district_rule()
    {
        var p = await PlaceIdsAsync();
        // pavement: the city rule is for main streets only, the district rules cover every road type
        Assert.Equal("Manisa Büyükşehir Belediyesi", (await ResolveAsync(Pavement, p.City, p.Yunusemre, RoadClass.Main)).InstitutionName);
        Assert.Equal("Yunusemre Belediyesi", (await ResolveAsync(Pavement, p.City, p.Yunusemre, RoadClass.Local)).InstitutionName);
    }

    // ---------------- no rule ----------------

    [Fact]
    public async Task A_category_without_a_rule_goes_to_its_coordinator_institution()
    {
        var p = await PlaceIdsAsync();
        var result = await ResolveAsync(AbandonedVehicle, p.City, p.Yunusemre, RoadClass.Local);
        Assert.Equal("Manisa Büyükşehir Belediyesi", result.InstitutionName);
        Assert.Equal(RoutingSource.CategoryDefault, result.Source);
    }

    [Fact]
    public async Task A_category_without_a_rule_and_a_coordinator_is_unassigned()
    {
        var p = await PlaceIdsAsync();
        var result = await ResolveAsync(Noise, p.City, p.Yunusemre, null);
        Assert.Null(result.InstitutionId);
        Assert.Null(result.Source);
    }

    [Fact]
    public async Task An_inactive_institution_is_skipped()
    {
        var p = await PlaceIdsAsync();
        await SetActiveAsync("Yunusemre Belediyesi", false);
        try
        {
            // the district rule is skipped, the next fitting rule (the city rule) wins
            Assert.Equal("Manisa Büyükşehir Belediyesi", (await ResolveAsync(Roads, p.City, p.Yunusemre, RoadClass.Local)).InstitutionName);
        }
        finally { await SetActiveAsync("Yunusemre Belediyesi", true); }
    }

    [Fact]
    public async Task An_inactive_coordinator_institution_leaves_the_incident_unassigned()
    {
        var p = await PlaceIdsAsync();
        await SetActiveAsync("Manisa Büyükşehir Belediyesi", false);
        try
        {
            var result = await ResolveAsync(AbandonedVehicle, p.City, p.Yunusemre, RoadClass.Local);
            Assert.Null(result.InstitutionId);
        }
        finally { await SetActiveAsync("Manisa Büyükşehir Belediyesi", true); }
    }

    private async Task SetActiveAsync(string institutionName, bool active)
        => await factory.WithDbAsync(async db =>
        {
            var institution = await db.Institutions.SingleAsync(i => i.Name == institutionName);
            institution.IsActive = active;
            await db.SaveChangesAsync();
        });

    // ---------------- Lookup endpoints ----------------

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task The_resolve_endpoint_names_the_institution_and_how_it_was_found()
    {
        var p = await PlaceIdsAsync();
        var category = await CategoryIdAsync(Roads);
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var rule = await ReadJsonAsync(await citizen.GetAsync($"/Lookup/ResolveInstitution?categoryId={category}&cityId={p.City}&districtId={p.Yunusemre}&roadClass=Local"));
        Assert.Equal("Yunusemre Belediyesi", rule.GetProperty("institution").GetProperty("name").GetString());
        Assert.Equal("Rule", rule.GetProperty("source").GetString());
        Assert.False(string.IsNullOrEmpty(rule.GetProperty("institution").GetProperty("initials").GetString()));

        var vehicle = await CategoryIdAsync(AbandonedVehicle);
        var coordinator = await ReadJsonAsync(await citizen.GetAsync($"/Lookup/ResolveInstitution?categoryId={vehicle}&cityId={p.City}&districtId={p.Yunusemre}"));
        Assert.Equal("CategoryDefault", coordinator.GetProperty("source").GetString());

        var noise = await CategoryIdAsync(Noise);
        var nobody = await ReadJsonAsync(await citizen.GetAsync($"/Lookup/ResolveInstitution?categoryId={noise}&cityId={p.City}&districtId={p.Yunusemre}"));
        Assert.Equal(JsonValueKind.Null, nobody.GetProperty("institution").ValueKind);
        Assert.Equal(JsonValueKind.Null, nobody.GetProperty("source").ValueKind);
    }

    [Theory]
    [InlineData("categoryId=9999&cityId={city}&districtId={district}")]   // unknown category
    [InlineData("categoryId={category}&cityId=9999&districtId={district}")] // unknown city
    [InlineData("categoryId={category}&cityId={city}&districtId=9999")]     // unknown district
    [InlineData("categoryId={category}&cityId={city}&districtId={district}&roadClass=Highway")] // not a road class
    public async Task The_resolve_endpoint_refuses_values_that_do_not_exist(string query)
    {
        var p = await PlaceIdsAsync();
        var category = await CategoryIdAsync(Roads);
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var url = "/Lookup/ResolveInstitution?" + query.Replace("{category}", category.ToString()).Replace("{city}", p.City.ToString()).Replace("{district}", p.Yunusemre.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await citizen.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Only_citizens_can_use_the_resolve_and_road_class_endpoints()
    {
        var p = await PlaceIdsAsync();
        var category = await CategoryIdAsync(Roads);
        var resolve = $"/Lookup/ResolveInstitution?categoryId={category}&cityId={p.City}&districtId={p.Yunusemre}";
        const string roadClass = "/Lookup/RoadClass?highway=residential";

        var visitor = factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.Redirect, (await visitor.GetAsync(resolve)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await visitor.GetAsync(roadClass)).StatusCode);

        using var clerk = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        // wrong role: the cookie middleware sends the browser to the access denied page
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(await clerk.GetAsync(resolve)));
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(await clerk.GetAsync(roadClass)));

        // the district list stays public (Explore filter)
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/Lookup/Districts?cityId={p.City}")).StatusCode);
    }

    [Theory]
    [InlineData("highway=residential", "Local")]
    [InlineData("highway=primary", "Main")]
    [InlineData("highway=primary&ref=D550", "State")]
    [InlineData("highway=motorway", "State")]
    public async Task The_road_class_endpoint_uses_the_shared_mapping(string query, string expected)
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var json = await ReadJsonAsync(await citizen.GetAsync("/Lookup/RoadClass?" + query));
        Assert.Equal(expected, json.GetProperty("roadClass").GetString());
    }

    [Fact]
    public async Task The_road_class_endpoint_says_null_for_an_unknown_road()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var json = await ReadJsonAsync(await citizen.GetAsync("/Lookup/RoadClass?highway=footway"));
        Assert.Equal(JsonValueKind.Null, json.GetProperty("roadClass").ValueKind);
    }
}
