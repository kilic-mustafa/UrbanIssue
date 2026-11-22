using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>Admin dashboard (PROJECT_PLAN 7.3): totals, the unassigned queue and the distribution charts.</summary>
public class DashboardController(StatsService stats) : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
        => View(await stats.GetAdminDashboardStatsAsync(ct));
}
