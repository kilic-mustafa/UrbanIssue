using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Data;

namespace UrbanIssue.Web.Areas.Institution.Controllers;

public class DashboardController(AppDbContext db) : InstitutionBaseController
{
    // Empty dashboard. Status counters and charts are built in task E2/E4.
    public async Task<IActionResult> Index()
    {
        ViewData["InstitutionName"] = (await db.Institutions.FindAsync(CurrentInstitutionId))?.Name;
        return View();
    }
}
