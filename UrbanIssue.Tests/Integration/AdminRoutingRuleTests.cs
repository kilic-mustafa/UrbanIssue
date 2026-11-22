using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E1: routing rules (bulk create with the four-part conflict check, list filters, delete).</summary>
[Collection(IntegrationCollection.Name)]
public class AdminRoutingRuleTests(AppFactory factory)
{
    private async Task<T> WithServiceAsync<T>(Func<RoutingRuleAdminService, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<RoutingRuleAdminService>());
    }

    private async Task<(int CityId, int DistrictId)> ManisaAsync()
        => await factory.WithDbAsync(async db =>
        {
            var city = await db.Cities.SingleAsync(c => c.Name == "Manisa");
            var district = await db.Districts.Where(d => d.CityId == city.Id).OrderBy(d => d.Id).FirstAsync();
            return (city.Id, district.Id);
        });

    private static string TableOf(string html)
    {
        var start = html.IndexOf("<tbody>", StringComparison.Ordinal);
        return html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
    }

    private Task<int> RuleCountAsync(params int[] categoryIds)
        => factory.WithDbAsync(db => db.RoutingRules.CountAsync(r => categoryIds.Contains(r.CategoryId)));

    private async Task<RuleCreateRequest> RequestAsync(int institutionId, int[] categoryIds, bool district = false, RoadClass? road = null)
    {
        var (cityId, districtId) = await ManisaAsync();
        return new RuleCreateRequest(institutionId, cityId, district ? districtId : null, road, categoryIds);
    }

    // ---------------- Service ----------------

    [Fact]
    public async Task Bulk_create_makes_one_rule_per_category()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var one = await scope.AddCategoryAsync("One");
        var two = await scope.AddCategoryAsync("Two");

        var result = await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [one.Id, two.Id, one.Id], district: true, road: RoadClass.Local)));

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Count); // a category ticked twice counts once
        var rules = await factory.WithDbAsync(db => db.RoutingRules.Where(r => r.InstitutionId == institution.Id).ToListAsync());
        Assert.Equal(2, rules.Count);
        Assert.All(rules, r =>
        {
            Assert.NotNull(r.DistrictId);
            Assert.Equal(RoadClass.Local, r.RoadClass);
            Assert.Equal(DateTimeKind.Utc, r.CreatedAt.Kind);
        });
    }

    [Fact]
    public async Task A_second_rule_for_the_same_category_region_and_road_type_is_a_conflict_that_names_the_owner()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var owner = await scope.AddInstitutionAsync("Owner");
        var newcomer = await scope.AddInstitutionAsync("Newcomer");
        var category = await scope.AddCategoryAsync();
        Assert.True((await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(owner.Id, [category.Id])))).Succeeded);

        var result = await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(newcomer.Id, [category.Id])));

        Assert.Equal(RuleCreateStatus.Conflict, result.Status);
        var conflict = Assert.Single(result.Conflicts);
        Assert.Equal(category.Id, conflict.Category.Id);
        Assert.Equal(owner.Name, conflict.InstitutionName);
        Assert.Equal(1, await RuleCountAsync(category.Id));
    }

    [Fact]
    public async Task A_conflict_in_one_category_creates_no_rule_for_the_others()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var owner = await scope.AddInstitutionAsync("Owner");
        var newcomer = await scope.AddInstitutionAsync("Newcomer");
        var taken = await scope.AddCategoryAsync("Taken");
        var free = await scope.AddCategoryAsync("Free");
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(owner.Id, [taken.Id])));

        var result = await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(newcomer.Id, [free.Id, taken.Id])));

        Assert.Equal(RuleCreateStatus.Conflict, result.Status);
        Assert.Equal([taken.Id], result.Conflicts.Select(c => c.Category.Id).ToArray());
        Assert.Equal(0, await RuleCountAsync(free.Id));
    }

    [Fact]
    public async Task Rules_that_differ_in_district_or_road_type_do_not_conflict()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var category = await scope.AddCategoryAsync();
        var created = new List<RuleCreateResult>
        {
            await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id]))),                                  // whole city, all roads
            await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id], district: true))),                 // one district
            await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id], road: RoadClass.State))),          // whole city, state roads
            await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id], district: true, road: RoadClass.Main)))
        };

        Assert.All(created, r => Assert.True(r.Succeeded));
        Assert.Equal(4, await RuleCountAsync(category.Id));

        // ... but the exact same four-part rule is refused again, also when the district and the road type are "all" (NULL)
        var repeat = await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id])));
        Assert.Equal(RuleCreateStatus.Conflict, repeat.Status);
    }

    [Fact]
    public async Task Invalid_requests_are_refused_and_create_nothing()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var inactiveInstitution = await scope.AddInstitutionAsync("Inactive", active: false);
        var category = await scope.AddCategoryAsync();
        var inactiveCategory = await scope.AddCategoryAsync("Off", active: false);
        var (otherCity, otherDistrict) = await scope.AddCityAsync();
        var (cityId, _) = await ManisaAsync();

        var cases = new Dictionary<string, RuleCreateRequest>
        {
            ["no category"] = new(institution.Id, cityId, null, null, []),
            ["unknown category"] = new(institution.Id, cityId, null, null, [int.MaxValue]),
            ["inactive category"] = new(institution.Id, cityId, null, null, [category.Id, inactiveCategory.Id]),
            ["inactive institution"] = new(inactiveInstitution.Id, cityId, null, null, [category.Id]),
            ["unknown institution"] = new(int.MaxValue, cityId, null, null, [category.Id]),
            ["unknown city"] = new(institution.Id, int.MaxValue, null, null, [category.Id]),
            ["district of another city"] = new(institution.Id, cityId, otherDistrict.Id, null, [category.Id]),
            ["unknown district"] = new(institution.Id, cityId, int.MaxValue, null, [category.Id]),
            ["undefined road type"] = new(institution.Id, cityId, null, (RoadClass)7, [category.Id])
        };

        foreach (var (name, request) in cases)
        {
            var result = await WithServiceAsync(s => s.CreateAsync(request));
            Assert.True(result.Status == RuleCreateStatus.Invalid, name);
        }
        Assert.Equal(0, await RuleCountAsync(category.Id, inactiveCategory.Id));
        Assert.NotEqual(otherCity.Id, cityId);
    }

    [Fact]
    public async Task Two_requests_for_the_same_area_at_the_same_time_create_exactly_one_rule()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var first = await scope.AddInstitutionAsync("First");
        var second = await scope.AddInstitutionAsync("Second");
        var category = await scope.AddCategoryAsync();
        var a = await RequestAsync(first.Id, [category.Id]);
        var b = await RequestAsync(second.Id, [category.Id]);

        var results = await Task.WhenAll(WithServiceAsync(s => s.CreateAsync(a)), WithServiceAsync(s => s.CreateAsync(b)));

        // Whether the code check or the unique index stops the second request, the outcome is the same
        Assert.Single(results, r => r.Status == RuleCreateStatus.Created);
        Assert.Single(results, r => r.Status == RuleCreateStatus.Conflict);
        Assert.Equal(1, await RuleCountAsync(category.Id));
    }

    [Fact]
    public async Task A_rule_can_be_deleted()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var category = await scope.AddCategoryAsync();
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id])));
        var id = await factory.WithDbAsync(db => db.RoutingRules.Where(r => r.CategoryId == category.Id).Select(r => r.Id).SingleAsync());

        Assert.True(await WithServiceAsync(s => s.DeleteAsync(id)));
        Assert.Equal(0, await RuleCountAsync(category.Id));
        Assert.False(await WithServiceAsync(s => s.DeleteAsync(id)));
    }

    // ---------------- Pages ----------------

    [Fact]
    public async Task The_rule_list_filters_by_institution_category_district_and_road_type()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var general = await scope.AddCategoryAsync("General");
        var state = await scope.AddCategoryAsync("State");
        var (_, districtId) = await ManisaAsync();
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [general.Id])));
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [state.Id], road: RoadClass.State)));
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [general.Id], district: true)));
        using var client = await AdminHttp.AdminAsync(factory);
        var prefix = $"/Admin/RoutingRules?institutionId={institution.Id}";

        var all = await AdminHttp.TextAsync(await client.GetAsync(prefix));
        Assert.Contains("3 kural", all);

        var onlyGeneral = await AdminHttp.TextAsync(await client.GetAsync(prefix + "&road=any"));
        Assert.Contains("2 kural", onlyGeneral);
        Assert.DoesNotContain(scope.Name("State"), TableOf(onlyGeneral)); // the filter boxes also list every category, so look at the table only

        var stateRoads = await AdminHttp.TextAsync(await client.GetAsync(prefix + "&road=State"));
        Assert.Contains("1 kural", stateRoads);
        Assert.Contains(scope.Name("State"), TableOf(stateRoads));
        Assert.Contains("Devlet yolu", TableOf(stateRoads));

        var wholeCity = await AdminHttp.TextAsync(await client.GetAsync(prefix + "&district=all"));
        Assert.Contains("2 kural", wholeCity);

        var oneDistrict = await AdminHttp.TextAsync(await client.GetAsync(prefix + $"&district={districtId}"));
        Assert.Contains("1 kural", oneDistrict);

        var byCategory = await AdminHttp.TextAsync(await client.GetAsync(prefix + $"&categoryId={state.Id}"));
        Assert.Contains("1 kural", byCategory);
    }

    [Theory]
    [InlineData("?district=abc")]
    [InlineData("?road=999")]
    [InlineData("?road=nonsense&district=-5")]
    [InlineData("?page=999")]
    [InlineData("?page=0")]
    [InlineData("?page=-3")]
    public async Task Garbage_filters_and_page_numbers_never_break_the_list(string query)
    {
        using var client = await AdminHttp.AdminAsync(factory);
        var response = await client.GetAsync("/Admin/RoutingRules" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("kayıttan", await AdminHttp.TextAsync(response));
    }

    [Fact]
    public async Task The_list_is_paged_by_twenty_and_the_page_links_keep_the_filters()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var (cityId, _) = await ManisaAsync();
        var districtIds = await factory.WithDbAsync(db => db.Districts.OrderBy(d => d.Id).Select(d => (int?)d.Id).ToListAsync());
        districtIds.Add(null); // the whole city: 17 districts + 1 = 18 rules per category

        foreach (var name in new[] { "Paged A", "Paged B" })
        {
            var category = await scope.AddCategoryAsync(name);
            foreach (var districtId in districtIds)
            {
                var created = await WithServiceAsync(s => s.CreateAsync(new RuleCreateRequest(institution.Id, cityId, districtId, null, [category.Id])));
                Assert.True(created.Succeeded);
            }
        }
        using var client = await AdminHttp.AdminAsync(factory);
        var filter = $"/Admin/RoutingRules?institutionId={institution.Id}&road=any";

        var first = await AdminHttp.TextAsync(await client.GetAsync(filter));
        Assert.Contains("36 kayıttan 1–20 arası gösteriliyor", first);
        Assert.Contains($"institutionId={institution.Id}&amp;road=any&amp;page=2", await client.GetStringAsync(filter)); // links keep both filters

        var second = await AdminHttp.TextAsync(await client.GetAsync(filter + "&page=2"));
        Assert.Contains("36 kayıttan 21–36 arası gösteriliyor", second);

        var beyond = await AdminHttp.TextAsync(await client.GetAsync(filter + "&page=99"));
        Assert.Contains("36 kayıttan 21–36 arası gösteriliyor", beyond); // past the end shows the last page
    }

    [Fact]
    public async Task The_rule_form_for_an_institution_shows_it_fixed_and_a_conflict_lists_the_owner()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var owner = await scope.AddInstitutionAsync("Owner");
        var newcomer = await scope.AddInstitutionAsync("Newcomer");
        var category = await scope.AddCategoryAsync();
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(owner.Id, [category.Id])));
        var (cityId, _) = await ManisaAsync();
        using var client = await AdminHttp.AdminAsync(factory);

        var form = await AdminHttp.TextAsync(await client.GetAsync($"/Admin/RoutingRules/Create?institutionId={newcomer.Id}"));
        Assert.Contains($"<b>{newcomer.Name}</b>", form);
        Assert.DoesNotContain("<select id=\"InstitutionId\"", form);

        var conflict = await HttpHelpers.PostFormAsync(client, "/Admin/RoutingRules/Create", "/Admin/RoutingRules/Create",
            new Dictionary<string, string>
            {
                ["InstitutionId"] = AdminHttp.Id(newcomer.Id), ["InstitutionFixed"] = "true", ["CityId"] = AdminHttp.Id(cityId),
                ["DistrictId"] = "", ["RoadClass"] = "", ["CategoryIds"] = AdminHttp.Id(category.Id)
            });
        var text = await AdminHttp.TextAsync(conflict);
        Assert.Equal(HttpStatusCode.OK, conflict.StatusCode);
        Assert.Contains("Aşağıdaki kategoriler için bu bölgede zaten bir kural var:", text);
        Assert.Contains($"<b>{owner.Name}</b>", text);
        Assert.Contains($"<b>{newcomer.Name}</b>", text); // still fixed after the error
        Assert.Equal(1, await RuleCountAsync(category.Id));
    }

    [Fact]
    public async Task The_rule_form_creates_rules_and_goes_back_to_a_local_page_only()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var one = await scope.AddCategoryAsync("One");
        var two = await scope.AddCategoryAsync("Two");
        var (cityId, districtId) = await ManisaAsync();
        using var client = await AdminHttp.AdminAsync(factory);

        HttpRequestMessage Post(string returnUrl, int[] categories, string token)
        {
            var fields = new List<KeyValuePair<string, string>>
            {
                new("__RequestVerificationToken", token), new("InstitutionId", AdminHttp.Id(institution.Id)), new("CityId", AdminHttp.Id(cityId)),
                new("DistrictId", AdminHttp.Id(districtId)), new("RoadClass", "Local"), new("ReturnUrl", returnUrl)
            };
            fields.AddRange(categories.Select(c => new KeyValuePair<string, string>("CategoryIds", AdminHttp.Id(c))));
            return new HttpRequestMessage(HttpMethod.Post, "/Admin/RoutingRules/Create") { Content = new FormUrlEncodedContent(fields) };
        }

        var token = HttpHelpers.ExtractToken(await client.GetStringAsync("/Admin/RoutingRules/Create"));
        var response = await client.SendAsync(Post("https://evil.example/", [one.Id, two.Id], token));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/RoutingRules", HttpHelpers.RedirectPath(response)); // the outside address was ignored
        Assert.Equal(2, await RuleCountAsync(one.Id, two.Id));

        var shown = await AdminHttp.TextAsync(await client.GetAsync("/Admin/RoutingRules?institutionId=" + institution.Id));
        Assert.Contains("2 kural oluşturuldu.", shown); // toast of the redirect
    }

    [Fact]
    public async Task The_rule_form_needs_an_institution_and_a_category()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (cityId, _) = await ManisaAsync();
        var category = await scope.AddCategoryAsync();
        using var client = await AdminHttp.AdminAsync(factory);
        var before = await factory.WithDbAsync(db => db.RoutingRules.CountAsync());

        var noCategory = await HttpHelpers.PostFormAsync(client, "/Admin/RoutingRules/Create", "/Admin/RoutingRules/Create",
            new Dictionary<string, string> { ["InstitutionId"] = "", ["CityId"] = AdminHttp.Id(cityId) });
        var text = await AdminHttp.TextAsync(noCategory);
        Assert.Equal(HttpStatusCode.OK, noCategory.StatusCode);
        Assert.Contains("Kurum ve en az bir kategori seçin.", text);
        Assert.Contains("field-validation-error", text);

        var unknownInstitution = await HttpHelpers.PostFormAsync(client, "/Admin/RoutingRules/Create", "/Admin/RoutingRules/Create",
            new Dictionary<string, string> { ["InstitutionId"] = AdminHttp.Id(int.MaxValue), ["CityId"] = AdminHttp.Id(cityId), ["CategoryIds"] = AdminHttp.Id(category.Id) });
        Assert.Equal(HttpStatusCode.OK, unknownInstitution.StatusCode);
        Assert.Contains("Kurum ve en az bir kategori seçin.", await AdminHttp.TextAsync(unknownInstitution));

        var badRoad = await HttpHelpers.PostFormAsync(client, "/Admin/RoutingRules/Create", "/Admin/RoutingRules/Create",
            new Dictionary<string, string>
            {
                ["InstitutionId"] = AdminHttp.Id(1), ["CityId"] = AdminHttp.Id(cityId), ["RoadClass"] = "Highway", ["CategoryIds"] = AdminHttp.Id(category.Id)
            });
        Assert.Equal(HttpStatusCode.OK, badRoad.StatusCode);

        Assert.Equal(before, await factory.WithDbAsync(db => db.RoutingRules.CountAsync()));
    }

    [Fact]
    public async Task A_rule_is_deleted_by_post_and_the_page_returns_to_the_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var category = await scope.AddCategoryAsync();
        await WithServiceAsync(async s => await s.CreateAsync(await RequestAsync(institution.Id, [category.Id])));
        var id = await factory.WithDbAsync(db => db.RoutingRules.Where(r => r.CategoryId == category.Id).Select(r => r.Id).SingleAsync());
        using var client = await AdminHttp.AdminAsync(factory);
        var page = $"/Admin/Institutions/Details/{institution.Id}";

        var details = await AdminHttp.TextAsync(await client.GetAsync(page));
        Assert.Contains(scope.Name("Category"), details);
        Assert.Contains($"/Admin/RoutingRules/Delete/{id}", details);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Admin/RoutingRules/Delete/{id}")).StatusCode); // delete is POST only

        var response = await HttpHelpers.PostFormAsync(client, page, $"/Admin/RoutingRules/Delete/{id}", new Dictionary<string, string> { ["returnUrl"] = page });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(page, HttpHelpers.RedirectPath(response));
        Assert.Equal(0, await RuleCountAsync(category.Id));

        var again = await HttpHelpers.PostFormAsync(client, page, $"/Admin/RoutingRules/Delete/{id}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }
}
