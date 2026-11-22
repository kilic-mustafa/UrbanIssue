using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E4: admin statistics. The numbers must agree with the database and with the lists they link to.</summary>
[Collection(IntegrationCollection.Name)]
public partial class AdminDashboardTests(AppFactory factory)
{
    [GeneratedRegex("""<span class="n">(\d+)</span>""")]
    private static partial Regex QueueCountRegex();

    private async Task<AdminDashboardStats> StatsAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<StatsService>().GetAdminDashboardStatsAsync();
    }

    [Fact]
    public async Task The_totals_match_the_database()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddInstitutionAsync("Passive", active: false);
        await scope.AddInstitutionUserAsync(a.Id, "staff");
        await scope.AddCitizenAsync("one");
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, suffix: "Solved", solvedAt: DateTime.UtcNow);
        await scope.AddIncidentAsync(null, suffix: "Queued");

        var stats = await StatsAsync();

        await factory.WithDbAsync(async db =>
        {
            var citizenRoleId = await db.Roles.Where(r => r.Name == AppRoles.Citizen).Select(r => r.Id).SingleAsync();
            Assert.Equal(await db.UserRoles.CountAsync(r => r.RoleId == citizenRoleId), stats.TotalCitizens);
            Assert.Equal(await db.Institutions.CountAsync(i => i.IsActive), stats.ActiveInstitutions); // the passive one is not counted
            Assert.Equal(await db.Users.CountAsync(u => u.InstitutionId != null), stats.InstitutionUsers);
            Assert.Equal(await db.Incidents.CountAsync(), stats.TotalIncidents);
            Assert.Equal(await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Solved), stats.SolvedIncidents);
            Assert.Equal(await db.Incidents.CountAsync(i => i.InstitutionId == null), stats.Unassigned);
        });
    }

    [Fact]
    public async Task Every_distribution_adds_up_to_the_number_of_incidents()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, suffix: "One", categorySortOrder: 1);
        await scope.AddIncidentAsync(null, suffix: "Two", categorySortOrder: 2);
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Rejected, suffix: "Three", categorySortOrder: 2);

        var stats = await StatsAsync();

        Assert.Equal(stats.TotalIncidents, stats.ByStatus.Values.Sum());
        Assert.Equal(stats.TotalIncidents, stats.ByInstitution.Sum(i => i.Count));
        Assert.Equal(stats.TotalIncidents, stats.ByCategory.Sum(c => c.Count));
        Assert.Equal(stats.TotalIncidents, stats.ByDistrict.Sum(d => d.Count)); // the seeded data uses few districts, far below the bar limit
        Assert.Equal(5, stats.ByStatus.Count);

        var queued = Assert.Single(stats.ByInstitution, i => i.IsUnassigned);
        Assert.Equal(stats.Unassigned, queued.Count);
        Assert.Equal(queued, stats.ByInstitution[^1]); // the unassigned bar is the last one
        var own = Assert.Single(stats.ByInstitution, i => i.Name == a.Name);
        Assert.Equal(2, own.Count);

        Assert.Contains(stats.ByDistrict, d => d.Name == "Manisa / Yunusemre");
    }

    [Fact]
    public async Task The_trend_counts_the_last_30_local_days_and_ignores_older_incidents()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var before = await StatsAsync();
        await scope.AddIncidentAsync(a.Id, suffix: "Today", createdAt: DateTime.UtcNow.AddMinutes(-5));
        await scope.AddIncidentAsync(a.Id, suffix: "Old", createdAt: DateTime.UtcNow.AddDays(-45));

        var after = await StatsAsync();

        Assert.Equal(StatsService.TrendDayCount, after.Trend.Count);
        Assert.Equal(StatsService.TrendDayCount, after.TrendDays.Count);
        Assert.Equal(after.Last30Days, after.Trend.Sum());
        Assert.Equal(before.Last30Days + 1, after.Last30Days); // only the recent one
        Assert.Equal(before.TotalIncidents + 2, after.TotalIncidents); // both count in the totals
        Assert.Equal(after.TrendDays.Max(), after.TrendDays[^1]);
    }

    [Fact]
    public async Task Inactive_institutions_without_incidents_are_not_charted_but_with_incidents_they_are()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var quiet = await scope.AddInstitutionAsync("QuietPassive", active: false);
        var busy = await scope.AddInstitutionAsync("BusyPassive", active: false);
        var active = await scope.AddInstitutionAsync("ActiveEmpty");
        await scope.AddIncidentAsync(busy.Id, suffix: "Left");

        var stats = await StatsAsync();

        Assert.DoesNotContain(stats.ByInstitution, i => i.Name == quiet.Name);
        Assert.Equal(1, Assert.Single(stats.ByInstitution, i => i.Name == busy.Name).Count);
        Assert.Equal(0, Assert.Single(stats.ByInstitution, i => i.Name == active.Name).Count);
    }

    [Fact]
    public async Task The_dashboard_page_shows_the_numbers_and_links_into_the_matching_lists()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddIncidentAsync(null, suffix: "Queued");
        await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, suffix: "Working");
        using var admin = await AdminHttp.AdminAsync(factory);
        var stats = await StatsAsync();

        var response = await admin.GetAsync("/Admin");
        var html = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"{stats.Unassigned} sorun kurum ataması bekliyor", html);
        Assert.Contains("/Admin/Incidents?tab=unassigned", html);
        Assert.Contains("/Admin/Incidents?status=InProgress", html);
        Assert.Contains($"<span class=\"val\">{stats.TotalIncidents}</span>", html);
        Assert.Contains($"<span class=\"val\">{stats.TotalCitizens}</span>", html);
        Assert.Contains("data-chart=", html);
        Assert.Contains("chart.js", html);
        Assert.Contains("Atanmamış", html); // the unassigned bar of the institution chart

        // the number of the queue tab of the list is the number of the dashboard
        var list = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents"));
        Assert.Equal(stats.Unassigned, int.Parse(QueueCountRegex().Match(list).Groups[1].Value));
        // and the count behind a status box is the count of the filtered list
        var inProgressList = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents?status=InProgress"));
        Assert.Contains($"{stats.ByStatus[IncidentStatus.InProgress]} kayıttan", inProgressList);
    }

    [Fact]
    public async Task The_queue_alert_is_shown_exactly_when_something_waits_in_the_queue()
    {
        using var admin = await AdminHttp.AdminAsync(factory);
        var waiting = await StatsAsync();
        Assert.True(waiting.Unassigned > 0); // the seeded data has an unassigned incident
        Assert.Contains("queue-alert", await AdminHttp.TextAsync(await admin.GetAsync("/Admin")));

        // with the queue emptied (restored in the finally block) the alert is gone
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var holder = await scope.AddInstitutionAsync("Holder");
        var moved = await factory.WithDbAsync(async db =>
        {
            var ids = await db.Incidents.Where(i => i.InstitutionId == null).Select(i => i.Id).ToListAsync();
            await db.Incidents.Where(i => ids.Contains(i.Id)).ExecuteUpdateAsync(s => s.SetProperty(i => i.InstitutionId, holder.Id));
            return ids;
        });
        try
        {
            var html = await AdminHttp.TextAsync(await admin.GetAsync("/Admin"));
            Assert.DoesNotContain("queue-alert", html);
            Assert.DoesNotContain("kurum ataması bekliyor", html);
        }
        finally
        {
            await factory.WithDbAsync(db => db.Incidents.Where(i => moved.Contains(i.Id)).ExecuteUpdateAsync(s => s.SetProperty(i => i.InstitutionId, (int?)null)));
        }
    }
}
