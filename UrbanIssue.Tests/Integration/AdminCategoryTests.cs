using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E1: categories (create, edit, coordinator institution, order, activate / deactivate).</summary>
[Collection(IntegrationCollection.Name)]
public class AdminCategoryTests(AppFactory factory)
{
    private async Task<T> WithServiceAsync<T>(Func<CategoryAdminService, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<CategoryAdminService>());
    }

    private static CategoryInput Input(string name, int? coordinator = null, string icon = "bi-tag", string tone = "blue")
        => new(name, name + " EN", icon, tone, coordinator);

    private Task<UrbanIssue.Web.Models.Category> ReloadAsync(int id) => factory.WithDbAsync(db => db.Categories.AsNoTracking().SingleAsync(c => c.Id == id));

    // ---------------- Service ----------------

    [Fact]
    public async Task A_new_category_goes_to_the_end_of_the_order_and_is_active()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var lastOrder = await factory.WithDbAsync(db => db.Categories.MaxAsync(c => c.SortOrder));

        var result = await WithServiceAsync(s => s.SaveAsync(null,
            new CategoryInput($"  {scope.Name("Water")}  ", "  Water EN  ", " bi-droplet ", "mint", institution.Id)));

        Assert.True(result.Succeeded);
        var saved = await ReloadAsync(result.Id!.Value);
        Assert.Equal(scope.Name("Water"), saved.NameTr);
        Assert.Equal("Water EN", saved.NameEn);
        Assert.Equal("bi-droplet", saved.Icon);
        Assert.Equal("mint", saved.ColorKey);
        Assert.Equal(institution.Id, saved.DefaultInstitutionId);
        Assert.Equal(lastOrder + 1, saved.SortOrder);
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task Editing_keeps_the_order_and_can_clear_the_coordinator()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var category = await scope.AddCategoryAsync(defaultInstitutionId: institution.Id);

        var result = await WithServiceAsync(s => s.SaveAsync(category.Id, Input(scope.Name("Renamed"), coordinator: null, icon: "bi-tree", tone: "violet")));

        Assert.True(result.Succeeded);
        var saved = await ReloadAsync(category.Id);
        Assert.Equal(scope.Name("Renamed"), saved.NameTr);
        Assert.Equal("violet", saved.ColorKey);
        Assert.Null(saved.DefaultInstitutionId);
        Assert.Equal(category.SortOrder, saved.SortOrder);
    }

    [Fact]
    public async Task The_coordinator_must_be_an_active_institution_unless_it_is_unchanged()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inactive = await scope.AddInstitutionAsync("Inactive", active: false);
        var keeper = await scope.AddInstitutionAsync("Keeper");
        var before = await factory.WithDbAsync(db => db.Categories.CountAsync());

        var refusedNew = await WithServiceAsync(s => s.SaveAsync(null, Input(scope.Name("A"), inactive.Id)));
        var unknown = await WithServiceAsync(s => s.SaveAsync(null, Input(scope.Name("B"), int.MaxValue)));
        Assert.Equal(CategorySaveStatus.InstitutionInvalid, refusedNew.Status);
        Assert.Equal(CategorySaveStatus.InstitutionInvalid, unknown.Status);
        Assert.Equal(before, await factory.WithDbAsync(db => db.Categories.CountAsync()));

        var category = await scope.AddCategoryAsync(defaultInstitutionId: keeper.Id);
        await factory.WithDbAsync(db => db.Institutions.Where(i => i.Id == keeper.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, false)));
        var unchanged = await WithServiceAsync(s => s.SaveAsync(category.Id, Input(scope.Name("Same"), keeper.Id)));
        var switched = await WithServiceAsync(s => s.SaveAsync(category.Id, Input(scope.Name("Same"), inactive.Id)));

        Assert.True(unchanged.Succeeded);
        Assert.Equal(CategorySaveStatus.InstitutionInvalid, switched.Status);
        Assert.Equal(keeper.Id, (await ReloadAsync(category.Id)).DefaultInstitutionId);
    }

    [Fact]
    public async Task Saving_an_unknown_category_reports_not_found()
    {
        var result = await WithServiceAsync(s => s.SaveAsync(int.MaxValue, Input("Nobody")));
        Assert.Equal(CategorySaveStatus.NotFound, result.Status);
        Assert.False(await WithServiceAsync(s => s.MoveAsync(int.MaxValue, true)));
        Assert.False(await WithServiceAsync(s => s.SetActiveAsync(int.MaxValue, false)));
    }

    [Fact]
    public async Task Moving_swaps_neighbours_and_keeps_the_numbers_one_to_n()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var first = await scope.AddCategoryAsync("First");
        var second = await scope.AddCategoryAsync("Second");

        Assert.True(await WithServiceAsync(s => s.MoveAsync(second.Id, up: true)));

        Assert.True((await ReloadAsync(second.Id)).SortOrder < (await ReloadAsync(first.Id)).SortOrder);
        var orders = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).Select(c => c.SortOrder).ToListAsync());
        Assert.Equal(Enumerable.Range(1, orders.Count), orders);

        Assert.True(await WithServiceAsync(s => s.MoveAsync(second.Id, up: false)));
        Assert.True((await ReloadAsync(first.Id)).SortOrder < (await ReloadAsync(second.Id)).SortOrder);
    }

    [Fact]
    public async Task Moving_the_first_up_or_the_last_down_changes_nothing()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var last = await scope.AddCategoryAsync("Last");
        var firstId = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).Select(c => c.Id).FirstAsync());
        var before = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).Select(c => c.Id).ToListAsync());

        Assert.True(await WithServiceAsync(s => s.MoveAsync(firstId, up: true)));
        Assert.True(await WithServiceAsync(s => s.MoveAsync(last.Id, up: false)));

        Assert.Equal(before, await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).Select(c => c.Id).ToListAsync()));
    }

    [Fact]
    public async Task A_category_can_be_deactivated_and_activated_again_but_not_deleted()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var category = await scope.AddCategoryAsync();

        Assert.True(await WithServiceAsync(s => s.SetActiveAsync(category.Id, false)));
        Assert.False((await ReloadAsync(category.Id)).IsActive);
        Assert.True(await WithServiceAsync(s => s.SetActiveAsync(category.Id, true)));
        Assert.True((await ReloadAsync(category.Id)).IsActive);
    }

    // ---------------- Pages ----------------

    [Fact]
    public async Task The_category_list_shows_the_coordinator_institution_and_the_order_buttons()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        await scope.AddCategoryAsync("Listed", institution.Id);
        using var client = await AdminHttp.AdminAsync(factory);

        var response = await client.GetAsync("/Admin/Categories");
        var text = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(scope.Name("Listed"), text);
        Assert.Contains(institution.Name, text);
        Assert.Contains("Çöp ve Atık", text);
        Assert.Contains("Koordinatör kurum", text);
    }

    [Fact]
    public async Task An_admin_creates_edits_moves_and_deactivates_a_category_in_the_browser_flow()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        using var client = await AdminHttp.AdminAsync(factory);

        var create = await HttpHelpers.PostFormAsync(client, "/Admin/Categories/Create", "/Admin/Categories/Create",
            new Dictionary<string, string>
            {
                ["NameTr"] = scope.Name("Gürültü"), ["NameEn"] = scope.Name("Noise"), ["Icon"] = "bi-volume-up",
                ["ColorKey"] = "coral", ["DefaultInstitutionId"] = AdminHttp.Id(institution.Id)
            });
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        Assert.Equal("/Admin/Categories", HttpHelpers.RedirectPath(create));
        var category = await factory.WithDbAsync(db => db.Categories.SingleAsync(c => c.NameTr == scope.Name("Gürültü")));
        Assert.Equal("coral", category.ColorKey);

        var edit = await HttpHelpers.PostFormAsync(client, $"/Admin/Categories/Edit/{category.Id}", $"/Admin/Categories/Edit/{category.Id}",
            new Dictionary<string, string>
            {
                ["NameTr"] = scope.Name("Ses"), ["NameEn"] = scope.Name("Sound"), ["Icon"] = "bi-music-note", ["ColorKey"] = "sun", ["DefaultInstitutionId"] = ""
            });
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        var edited = await ReloadAsync(category.Id);
        Assert.Equal(scope.Name("Ses"), edited.NameTr);
        Assert.Null(edited.DefaultInstitutionId);

        var up = await HttpHelpers.PostFormAsync(client, "/Admin/Categories", $"/Admin/Categories/Move/{category.Id}",
            new Dictionary<string, string> { ["direction"] = "up" });
        Assert.Equal(HttpStatusCode.Redirect, up.StatusCode);
        Assert.True((await ReloadAsync(category.Id)).SortOrder < edited.SortOrder);

        var toggle = await HttpHelpers.PostFormAsync(client, "/Admin/Categories", $"/Admin/Categories/Toggle/{category.Id}",
            new Dictionary<string, string> { ["active"] = "false" });
        Assert.Equal(HttpStatusCode.Redirect, toggle.StatusCode);
        Assert.False((await ReloadAsync(category.Id)).IsActive);

        Assert.Equal(HttpStatusCode.NotFound,
            (await HttpHelpers.PostFormAsync(client, "/Admin/Categories", "/Admin/Categories/Move/2147483647", new Dictionary<string, string> { ["direction"] = "up" })).StatusCode);
    }

    [Theory]
    [InlineData("", "Ad", "bi-tag", "blue")]            // missing Turkish name
    [InlineData("Ad", "", "bi-tag", "blue")]            // missing English name
    [InlineData("Ad", "Name", "", "blue")]              // missing icon
    [InlineData("Ad", "Name", "fa-solid fa-car", "blue")] // not a Bootstrap icon class
    [InlineData("Ad", "Name", "bi-<script>", "blue")]   // markup in the icon
    [InlineData("Ad", "Name", "bi-tag", "red")]         // not a theme tone
    [InlineData("Ad", "Name", "bi-tag", "")]            // missing tone
    public async Task The_category_form_refuses_invalid_input_and_saves_nothing(string nameTr, string nameEn, string icon, string tone)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        using var client = await AdminHttp.AdminAsync(factory);
        var before = await factory.WithDbAsync(db => db.Categories.CountAsync());

        var response = await HttpHelpers.PostFormAsync(client, "/Admin/Categories/Create", "/Admin/Categories/Create",
            new Dictionary<string, string>
            {
                ["NameTr"] = nameTr.Length == 0 ? "" : scope.Name(nameTr), ["NameEn"] = nameEn, ["Icon"] = icon, ["ColorKey"] = tone, ["DefaultInstitutionId"] = ""
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("field-validation-error", await AdminHttp.TextAsync(response));
        Assert.Equal(before, await factory.WithDbAsync(db => db.Categories.CountAsync()));
    }

    [Fact]
    public async Task The_form_refuses_an_inactive_coordinator()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inactive = await scope.AddInstitutionAsync("Inactive", active: false);
        using var client = await AdminHttp.AdminAsync(factory);

        var response = await HttpHelpers.PostFormAsync(client, "/Admin/Categories/Create", "/Admin/Categories/Create",
            new Dictionary<string, string>
            {
                ["NameTr"] = scope.Name("Never"), ["NameEn"] = "Never", ["Icon"] = "bi-tag", ["ColorKey"] = "blue",
                ["DefaultInstitutionId"] = AdminHttp.Id(inactive.Id)
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Geçersiz değer.", await AdminHttp.TextAsync(response));
        Assert.False(await factory.WithDbAsync(db => db.Categories.AnyAsync(c => c.NameTr == scope.Name("Never"))));
    }

    [Fact]
    public async Task The_edit_form_loads_the_category_and_unknown_ids_give_404()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var category = await scope.AddCategoryAsync("Loaded");
        using var client = await AdminHttp.AdminAsync(factory);

        var form = await client.GetAsync($"/Admin/Categories/Edit/{category.Id}");
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
        Assert.Contains(scope.Name("Loaded"), await AdminHttp.TextAsync(form));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Admin/Categories/Edit/2147483647")).StatusCode);
    }
}
