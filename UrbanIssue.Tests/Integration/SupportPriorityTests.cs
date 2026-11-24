using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>
/// PROJECT_PLAN 6.5.1 in the institution and admin panels: the Support column and the "most urgent / newest" order of the lists,
/// the support pill on the details pages, and the "your supported request was solved" notification.
/// </summary>
[Collection(IntegrationCollection.Name)]
public class SupportPriorityTests(AppFactory factory)
{
    private const string Mert = "mert@example.com";
    private const string Zeynep = "zeynep@example.com";
    private const string Can = "can@example.com";

    private static string TableOf(string html)
    {
        var start = html.IndexOf("<tbody>", StringComparison.Ordinal);
        return html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
    }

    private Task<string> UserIdAsync(string email) => factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    private async Task SupportAsync(int incidentId, params string[] emails)
    {
        foreach (var email in emails)
        {
            var userId = await UserIdAsync(email);
            await factory.WithDbAsync(async db =>
            {
                db.Supports.Add(new Support { IncidentId = incidentId, UserId = userId });
                await db.SaveChangesAsync();
            });
        }
    }

    /// <summary>One institution with: top (3 supports), newer (1), older (1), plus a solved (3) and a rejected (1) request.</summary>
    private async Task<(Institution Inst, ApplicationUser User, Incident Top, Incident Newer, Incident Older, Incident Solved, Incident Rejected)> SeedAsync(AdminTestScope scope)
    {
        var inst = await scope.AddInstitutionAsync("P");
        var user = await scope.AddInstitutionUserAsync(inst.Id, "staff");
        var older = await scope.AddIncidentAsync(inst.Id, IncidentStatus.InProgress, "Older", createdAt: DateTime.UtcNow.AddHours(-30));
        var newer = await scope.AddIncidentAsync(inst.Id, IncidentStatus.UnderReview, "Newer", createdAt: DateTime.UtcNow.AddHours(-5));
        var top = await scope.AddIncidentAsync(inst.Id, IncidentStatus.New, "Top", createdAt: DateTime.UtcNow.AddHours(-20));
        var solved = await scope.AddIncidentAsync(inst.Id, IncidentStatus.Solved, "Solved", createdAt: DateTime.UtcNow.AddHours(-1), solvedAt: DateTime.UtcNow);
        var rejected = await scope.AddIncidentAsync(inst.Id, IncidentStatus.Rejected, "Rejected", createdAt: DateTime.UtcNow.AddHours(-2));
        await SupportAsync(top.Id, Mert, Zeynep, Can);
        await SupportAsync(newer.Id, Mert);
        await SupportAsync(older.Id, Mert);
        await SupportAsync(solved.Id, Mert, Zeynep, Can);
        await SupportAsync(rejected.Id, Mert);
        return (inst, user, top, newer, older, solved, rejected);
    }

    private static void AssertInOrder(string html, AdminTestScope scope, params string[] suffixes)
    {
        var positions = suffixes.Select(s => html.IndexOf(scope.Name(s), StringComparison.Ordinal)).ToArray();
        Assert.All(positions, p => Assert.True(p >= 0));
        Assert.Equal(positions.OrderBy(p => p), positions);
    }

    // ---------------- Institution list ----------------

    [Fact]
    public async Task The_institution_list_defaults_to_the_most_supported_open_requests()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var client = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var html = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents"));
        var table = TableOf(html);

        AssertInOrder(table, scope, "Top", "Newer", "Older"); // 3 supports first; among the equals the newer one first
        Assert.DoesNotContain(scope.Name("Solved"), table);    // closed requests do not appear in the priority order
        Assert.DoesNotContain(scope.Name("Rejected"), table);
        Assert.Contains("<th>Destek</th>", html);
        Assert.Contains("</i>3</span>", table);                // the support pill of the most supported request
        Assert.Contains("<option value=\"priority\" selected", html);
        Assert.Contains("En öncelikli", html);
    }

    [Fact]
    public async Task The_newest_order_lists_the_active_requests_and_the_solved_tab_the_closed_ones_newest_first()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var client = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var html = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents?sort=newest"));
        var table = TableOf(html);

        AssertInOrder(table, scope, "Newer", "Top", "Older");
        Assert.DoesNotContain(scope.Name("Solved"), table);
        Assert.Contains("<option value=\"newest\" selected", html);

        var closed = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents?state=solved"));
        AssertInOrder(TableOf(closed), scope, "Solved", "Rejected");
        Assert.DoesNotContain(scope.Name("Top"), TableOf(closed));
        Assert.DoesNotContain("name=\"sort\"", closed);   // the closed requests have no priority order
    }

    [Fact]
    public async Task In_the_priority_order_the_status_filter_offers_only_open_statuses_and_drops_a_closed_one()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var client = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var priority = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents?status=Solved"));
        Assert.DoesNotContain("<option value=\"Solved\"", priority);
        Assert.DoesNotContain("<option value=\"Rejected\"", priority);
        Assert.Contains("<option value=\"InProgress\"", priority);
        Assert.DoesNotContain("Filtreleri temizle", priority);           // the closed status was dropped, so no filter is active
        Assert.Contains(scope.Name("Top"), TableOf(priority));            // and the open requests are listed

        var newest = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents?status=Solved&state=solved"));
        Assert.Contains("<option value=\"Solved\" selected", newest);
        Assert.Contains(scope.Name("Solved"), TableOf(newest));
        Assert.DoesNotContain(scope.Name("Top"), TableOf(newest));
    }

    [Theory]
    [InlineData("/Institution/Incidents?sort=bogus")]
    [InlineData("/Institution/Incidents?sort=")]
    [InlineData("/Institution/Incidents?sort=NEWEST&page=-2")]
    public async Task A_garbled_sort_never_breaks_the_list(string url)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var client = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(scope.Name("Top"), TableOf(await AdminHttp.TextAsync(response)));
    }

    [Fact]
    public async Task The_map_has_no_order_selector_and_follows_the_active_and_solved_tabs()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var client = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var map = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents/Map?sort=newest"));
        Assert.DoesNotContain("name=\"sort\"", map);                       // no selector on the map
        Assert.DoesNotContain("<option value=\"Solved\"", map);            // the active tab offers the open statuses only
        var solvedMap = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents/Map?state=solved"));
        Assert.Contains("<option value=\"Solved\"", solvedMap);
        Assert.Contains("<option value=\"Rejected\"", solvedMap);
        Assert.DoesNotContain("Liste", map[map.IndexOf("class=\"ui-card filter-bar", StringComparison.Ordinal)..]);   // no list/map switch (the side menu has both)

        // the pins follow the tab, whatever the order
        foreach (var sort in new[] { "priority", "newest" })
        {
            using var pins = JsonDocument.Parse(await client.GetStringAsync($"/Institution/Incidents/MapData?sort={sort}"));
            var urls = pins.RootElement.EnumerateArray().Select(p => p.GetProperty("url").GetString()!).ToList();
            Assert.Contains(urls, u => u.EndsWith("/" + data.Top.Id));
            Assert.DoesNotContain(urls, u => u.EndsWith("/" + data.Solved.Id));
        }
        using var closedPins = JsonDocument.Parse(await client.GetStringAsync("/Institution/Incidents/MapData?state=solved"));
        var closedUrls = closedPins.RootElement.EnumerateArray().Select(p => p.GetProperty("url").GetString()!).ToList();
        Assert.Contains(closedUrls, u => u.EndsWith("/" + data.Solved.Id));
        Assert.DoesNotContain(closedUrls, u => u.EndsWith("/" + data.Top.Id));
    }

    [Fact]
    public async Task The_list_shows_zero_support_and_counts_only_the_requests_of_its_own_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        var other = await scope.AddInstitutionAsync("Other");
        var foreign = await scope.AddIncidentAsync(other.Id, IncidentStatus.New, "Foreign");
        await SupportAsync(foreign.Id, Mert, Zeynep);
        var quiet = await scope.AddIncidentAsync(data.Inst.Id, IncidentStatus.New, "Quiet", createdAt: DateTime.UtcNow.AddHours(-40));
        using var client = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var table = TableOf(await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents")));

        Assert.DoesNotContain(scope.Name("Foreign"), table);
        Assert.Contains(scope.Name("Quiet"), table);
        var quietRow = table[table.IndexOf(scope.Name("Quiet"), StringComparison.Ordinal)..];
        Assert.Contains("</i>0</span>", quietRow[..quietRow.IndexOf("</tr>", StringComparison.Ordinal)]);
        Assert.True(quiet.Id > 0);
        AssertInOrder(table, scope, "Top", "Older", "Quiet"); // zero supports come last
    }

    // ---------------- Admin list ----------------

    [Theory]
    [InlineData(false, "/Institution/Incidents")]
    [InlineData(false, "/Institution/Incidents/Map")]
    [InlineData(true, "/Admin/Incidents")]
    [InlineData(true, "/Admin/Incidents/Map")]
    public async Task The_four_list_and_map_pages_have_the_active_and_solved_tabs(bool admin, string url)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var client = admin ? await AdminHttp.AdminAsync(factory) : await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);

        var html = await AdminHttp.TextAsync(await client.GetAsync(url));
        var tabs = html[html.IndexOf("id=\"stateTabs\"", StringComparison.Ordinal)..];
        tabs = tabs[..tabs.IndexOf("</div>", StringComparison.Ordinal)];

        Assert.Contains("Aktif", tabs);
        Assert.Contains("Kapananlar", tabs);
        Assert.Contains("state=solved", tabs);
        Assert.Contains("class=\"active\"", tabs);   // the active tab is the default
    }

    [Fact]
    public async Task The_admin_list_has_the_same_support_column_and_orders()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var admin = await AdminHttp.AdminAsync(factory);

        var priority = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={data.Inst.Id}"));
        var table = TableOf(priority);
        AssertInOrder(table, scope, "Top", "Newer", "Older");
        Assert.DoesNotContain(scope.Name("Solved"), table);
        Assert.Contains("<th>Destek</th>", priority);
        Assert.Contains("</i>3</span>", table);
        Assert.Contains("<option value=\"priority\" selected", priority);

        var newest = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={data.Inst.Id}&sort=newest"));
        AssertInOrder(TableOf(newest), scope, "Newer", "Top", "Older");
        var closedList = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={data.Inst.Id}&state=solved"));
        AssertInOrder(TableOf(closedList), scope, "Solved", "Rejected");

        var closedStatus = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={data.Inst.Id}&status=Rejected"));
        Assert.DoesNotContain("<option value=\"Rejected\"", closedStatus);
        Assert.Contains(scope.Name("Top"), TableOf(closedStatus));

        var map = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents/Map?sort=newest"));
        Assert.DoesNotContain("name=\"sort\"", map);
        Assert.DoesNotContain("<option value=\"Rejected\"", map);
        Assert.Contains("<option value=\"Rejected\"", await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents/Map?state=solved")));
    }

    [Fact]
    public async Task The_admin_queue_keeps_its_tab_when_the_order_changes()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        await scope.AddIncidentAsync(null, IncidentStatus.New, "Queued");
        using var admin = await AdminHttp.AdminAsync(factory);

        var html = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents?tab=unassigned&sort=newest"));

        Assert.Contains(scope.Name("Queued"), TableOf(html));
        Assert.Contains("name=\"tab\" value=\"unassigned\"", html);
        Assert.Contains("<option value=\"newest\" selected", html);
    }

    // ---------------- Details ----------------

    [Fact]
    public async Task Both_details_pages_show_the_support_count_as_a_pill()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        using var staff = await HttpHelpers.SignedInClientAsync(factory, data.User.Email!, AdminTestScope.UserPassword);
        using var admin = await AdminHttp.AdminAsync(factory);

        foreach (var html in new[]
        {
            await AdminHttp.TextAsync(await staff.GetAsync($"/Institution/Incidents/Details/{data.Top.Id}")),
            await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents/Details/{data.Top.Id}"))
        })
        {
            Assert.Contains("Destek", html);
            Assert.Contains("class=\"sup-count\"", html);
            Assert.Contains("</i>3</span>", html);
            Assert.Contains("3 kişi etkileniyor", html); // the same wording as in the wizard, as the tooltip
        }
    }

    // ---------------- Notification to the supporters ----------------

    private async Task<List<Notification>> SolvedNotificationsAsync(int incidentId)
        => await factory.WithDbAsync(db => db.Notifications.AsNoTracking()
            .Where(n => n.IncidentId == incidentId && n.Type == NotificationType.SupportedIncidentSolved).ToListAsync());

    private async Task<ManageResult> SolveAsync(Institution inst, ApplicationUser staff, Incident incident, IncidentStatus status = IncidentStatus.Solved)
    {
        using var provider = factory.Services.CreateScope();
        return await provider.ServiceProvider.GetRequiredService<IncidentManagementService>()
            .ChangeStatusAsync(incident.Id, inst.Id, staff.Id, status, null, null);
    }

    [Fact]
    public async Task Solving_a_request_notifies_each_supporter_once_but_not_the_owner()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        await SupportAsync(data.Top.Id, "elif@example.com"); // the owner supports the own request too

        Assert.True((await SolveAsync(data.Inst, data.User, data.Top)).Succeeded);

        var notifications = await SolvedNotificationsAsync(data.Top.Id);
        var supporters = new[] { await UserIdAsync(Mert), await UserIdAsync(Zeynep), await UserIdAsync(Can) };
        Assert.Equal(supporters.Order(), notifications.Select(n => n.UserId).Order()); // three people, once each, the owner is not among them
        Assert.All(notifications, n => Assert.False(n.IsRead));
        // the owner still gets the ordinary status notification
        var owner = await UserIdAsync("elif@example.com");
        Assert.Contains(await factory.WithDbAsync(db => db.Notifications.AsNoTracking().Where(n => n.IncidentId == data.Top.Id && n.UserId == owner).ToListAsync()),
            n => n.Type == NotificationType.StatusChanged);
    }

    [Fact]
    public async Task Only_solving_notifies_the_supporters_and_a_private_request_stays_silent()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        var secret = await scope.AddIncidentAsync(data.Inst.Id, IncidentStatus.New, "Secret", isPublic: false);
        await SupportAsync(secret.Id, Mert);

        Assert.True((await SolveAsync(data.Inst, data.User, data.Top, IncidentStatus.InProgress)).Succeeded);
        using (var provider = factory.Services.CreateScope())
        {
            var rejected = await provider.ServiceProvider.GetRequiredService<IncidentManagementService>()
                .ChangeStatusAsync(data.Newer.Id, data.Inst.Id, data.User.Id, IncidentStatus.Rejected, "no", null);
            Assert.True(rejected.Succeeded);
        }
        Assert.True((await SolveAsync(data.Inst, data.User, secret)).Succeeded);

        Assert.Empty(await SolvedNotificationsAsync(data.Top.Id));
        Assert.Empty(await SolvedNotificationsAsync(data.Newer.Id));
        Assert.Empty(await SolvedNotificationsAsync(secret.Id)); // its public page would answer 404
    }

    [Fact]
    public async Task Solving_again_after_a_reopen_notifies_again()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);

        Assert.True((await SolveAsync(data.Inst, data.User, data.Top)).Succeeded);
        Assert.True((await SolveAsync(data.Inst, data.User, data.Top, IncidentStatus.InProgress)).Succeeded);
        Assert.True((await SolveAsync(data.Inst, data.User, data.Top)).Succeeded);

        Assert.Equal(6, (await SolvedNotificationsAsync(data.Top.Id)).Count); // 3 supporters, twice
    }

    [Fact]
    public async Task The_admin_solving_a_request_notifies_the_supporters_too()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        var adminId = await UserIdAsync(AppFactory.AdminEmail);

        using (var provider = factory.Services.CreateScope())
        {
            var result = await provider.ServiceProvider.GetRequiredService<IncidentAdminService>().ChangeStatusAsync(data.Newer.Id, adminId, IncidentStatus.Solved, null);
            Assert.True(result.Succeeded);
        }

        var notifications = await SolvedNotificationsAsync(data.Newer.Id);
        Assert.Equal([await UserIdAsync(Mert)], notifications.Select(n => n.UserId));
    }

    [Fact]
    public async Task A_supporter_reads_the_notification_and_it_opens_the_public_page()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var data = await SeedAsync(scope);
        Assert.True((await SolveAsync(data.Inst, data.User, data.Top)).Succeeded);
        var mertId = await UserIdAsync(Mert);
        var notification = (await SolvedNotificationsAsync(data.Top.Id)).Single(n => n.UserId == mertId);
        using var mert = await HttpHelpers.SignedInClientAsync(factory, Mert, AppFactory.DemoPassword);

        var list = await AdminHttp.TextAsync(await mert.GetAsync("/Notifications"));
        Assert.Contains("Desteklediğiniz", list);

        var open = await mert.GetAsync($"/Notifications/Open/{notification.Id}");
        Assert.Equal($"/Explore/Details/{data.Top.Id}", HttpHelpers.RedirectPath(open));
    }
}
