using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Areas.Institution.Controllers;

/// <summary>Dashboard of the signed-in institution: status counters, averages, trend and category charts, latest requests.</summary>
public class DashboardController(AppDbContext db, StatsService stats) : InstitutionBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        ViewData["InstitutionName"] = await db.Institutions.AsNoTracking()
            .Where(i => i.Id == CurrentInstitutionId).Select(i => i.Name).FirstOrDefaultAsync(ct);
        return View(await stats.GetInstitutionDashboardStatsAsync(CurrentInstitutionId, ct));
    }
}
