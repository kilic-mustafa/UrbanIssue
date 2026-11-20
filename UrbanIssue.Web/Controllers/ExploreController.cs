using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Public feed and map of public incidents (PROJECT_PLAN 6.5). The pages are placeholders until task M3;
/// the support endpoint is already here because the wizard uses it too.
/// </summary>
public class ExploreController(IncidentReportService reports) : Controller
{
    [AllowAnonymous]
    public IActionResult Index() => this.ComingSoon("Nav_Explore");

    [AllowAnonymous]
    public IActionResult Map() => this.ComingSoon("Nav_Explore");

    /// <summary>Gives or takes back a support. JSON: <c>{ supported, count }</c>; 409 with <c>{ reason }</c> for an own or a closed incident.</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> Support(int id, CancellationToken ct)
    {
        var result = await reports.ToggleSupportAsync(id, User.GetUserId()!, ct);
        return result.Outcome switch
        {
            SupportOutcome.NotFound => NotFound(),
            SupportOutcome.Own => Conflict(new { reason = "own", count = result.Count }),
            SupportOutcome.Closed => Conflict(new { reason = "closed", count = result.Count }),
            _ => Json(new { supported = result.Outcome == SupportOutcome.Added, count = result.Count })
        };
    }
}
