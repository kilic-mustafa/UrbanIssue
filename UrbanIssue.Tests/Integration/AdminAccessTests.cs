using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Tests.Integration;

/// <summary>E1: only a SuperAdmin reaches the new admin pages and endpoints; the pages work for an admin.</summary>
[Collection(IntegrationCollection.Name)]
public class AdminAccessTests(AppFactory factory)
{
    public static TheoryData<string> AdminPages => new()
    {
        "/Admin/Institutions", "/Admin/Institutions/Create", "/Admin/InstitutionUsers", "/Admin/InstitutionUsers/Create",
        "/Admin/Categories", "/Admin/Categories/Create", "/Admin/RoutingRules", "/Admin/RoutingRules/Create"
    };

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task Visitors_are_sent_to_the_login_page(string url)
    {
        var response = await factory.CreateBrowser().GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(response));
    }

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task Citizens_and_institution_users_are_denied(string url)
    {
        foreach (var (email, password) in new[] { (AppFactory.CitizenEmail, AppFactory.DemoPassword), (AppFactory.InstitutionEmail, AppFactory.DemoPassword) })
        {
            using var client = await HttpHelpers.SignedInClientAsync(factory, email, password);
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
        }
    }

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task An_admin_sees_the_pages_in_the_panel_layout_with_the_menu_item_active(string url)
    {
        using var client = await AdminHttp.AdminAsync(factory);

        var response = await client.GetAsync(url);
        var html = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("layout-panel", html);
        Assert.Contains("side-link active", html);
        Assert.DoesNotContain("Yakında", html); // no placeholder any more
    }

    [Fact]
    public async Task Admin_posts_of_other_roles_are_denied_and_change_nothing()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var category = await scope.AddCategoryAsync();
        var user = await scope.AddInstitutionUserAsync(institution.Id);
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var posts = new[]
        {
            ($"/Admin/Institutions/Toggle/{institution.Id}", new Dictionary<string, string> { ["active"] = "false" }),
            ($"/Admin/InstitutionUsers/Toggle/{user.Id}", new Dictionary<string, string> { ["active"] = "false" }),
            ($"/Admin/InstitutionUsers/ResetPassword/{user.Id}", new Dictionary<string, string> { ["NewPassword"] = "Hacked-pass1" }),
            ($"/Admin/Categories/Toggle/{category.Id}", new Dictionary<string, string> { ["active"] = "false" }),
            ($"/Admin/Categories/Move/{category.Id}", new Dictionary<string, string> { ["direction"] = "up" }),
            ("/Admin/RoutingRules/Delete/1", new Dictionary<string, string>())
        };
        var rulesBefore = await factory.WithDbAsync(db => db.RoutingRules.CountAsync());

        foreach (var (url, fields) in posts)
        {
            var response = await HttpHelpers.PostFormAsync(client, "/Profile", url, fields);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
        }

        await factory.WithDbAsync(async db =>
        {
            Assert.True((await db.Institutions.SingleAsync(i => i.Id == institution.Id)).IsActive);
            Assert.True((await db.Users.SingleAsync(u => u.Id == user.Id)).IsActive);
            Assert.True((await db.Categories.SingleAsync(c => c.Id == category.Id)).IsActive);
            Assert.Equal(rulesBefore, await db.RoutingRules.CountAsync());
        });
    }

    [Fact]
    public async Task Admin_posts_without_an_anti_forgery_token_are_rejected()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        using var client = await AdminHttp.AdminAsync(factory);

        var response = await client.PostAsync($"/Admin/Institutions/Toggle/{institution.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["active"] = "false" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await factory.WithDbAsync(db => db.Institutions.SingleAsync(i => i.Id == institution.Id))).IsActive);
    }

    [Fact]
    public async Task The_pages_work_in_english_too()
    {
        try
        {
            using var client = await AdminHttp.AdminAsync(factory);
            // The language switch also saves the preferred language of the signed-in user (restored below)
            await HttpHelpers.PostFormAsync(client, "/Admin/Institutions", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/Admin" });

            var institutions = await AdminHttp.TextAsync(await client.GetAsync("/Admin/Institutions"));
            Assert.Contains("New institution", institutions);
            var rules = await AdminHttp.TextAsync(await client.GetAsync("/Admin/RoutingRules"));
            Assert.Contains("General rules only", rules);
        }
        finally
        {
            await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.AdminEmail)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredLanguage, "tr")));
        }
    }

    // ---------------- PagedList ----------------

    [Fact]
    public void Page_numbers_and_ranges_are_computed_from_the_totals()
    {
        var page = new PagedList<int> { Page = 2, PageSize = 20, TotalCount = 45 };
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(21, page.From);
        Assert.Equal(40, page.To);

        var last = new PagedList<int> { Page = 3, PageSize = 20, TotalCount = 45 };
        Assert.Equal(41, last.From);
        Assert.Equal(45, last.To);

        var empty = new PagedList<int> { Page = 1, PageSize = 20, TotalCount = 0 };
        Assert.Equal(1, empty.TotalPages);
        Assert.Equal(0, empty.From);
        Assert.Equal(0, empty.To);
    }

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(99, 3)]
    public async Task Loading_a_page_clamps_the_page_number(int requested, int expected)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var count = await factory.WithDbAsync(db => db.Categories.CountAsync());
        var pageSize = (int)Math.Ceiling(count / 3.0); // exactly three pages

        var page = await factory.WithDbAsync(db => PagedList<int>.CreateAsync(db.Categories.OrderBy(c => c.Id).Select(c => c.Id), requested, default, pageSize));

        Assert.Equal(expected, page.Page);
        Assert.Equal(3, page.TotalPages);
        Assert.NotEmpty(page.Items);
        Assert.True(page.Items.Count <= pageSize);
    }
}
