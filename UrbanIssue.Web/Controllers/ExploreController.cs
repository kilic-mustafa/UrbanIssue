using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Public feed and map of public incidents (PROJECT_PLAN 6.5). The pages are placeholders until task M3;
/// the support and comment endpoints are already here because the wizard and the detail page of the owner use them.
/// </summary>
public class ExploreController(IncidentReportService reports, IncidentCommentService comments) : Controller
{
    [AllowAnonymous]
    public IActionResult Index() => this.ComingSoon("Nav_Explore");

    /// <summary>Public detail page of an incident; the placeholder is replaced in task M3 (the own page already links here).</summary>
    [AllowAnonymous]
    public IActionResult Details(int id) => this.ComingSoon("Nav_Explore");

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

    /// <summary>Adds a public comment, then goes back to the page the form was on (the incident page of its owner or the public page).</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> Comment(int id, string? body, string? returnUrl, CancellationToken ct)
    {
        switch (await comments.AddAsync(User.GetUserId()!, id, body, ct))
        {
            case CommentOutcome.NotFound:
                return NotFound();
            case CommentOutcome.Added:
                this.SetToast("Detail_CommentAdded");
                break;
            default:
                this.SetToast("Validation_Required", "warn");
                break;
        }
        return BackToIncident(id, returnUrl);
    }

    /// <summary>Deletes the signed-in citizen's own comment.</summary>
    [HttpPost, Authorize(Roles = AppRoles.Citizen)]
    public async Task<IActionResult> DeleteComment(int id, string? returnUrl, CancellationToken ct)
    {
        var (outcome, incidentId) = await comments.DeleteOwnAsync(User.GetUserId()!, id, ct);
        if (outcome != CommentOutcome.Deleted) return NotFound();
        this.SetToast("Detail_CommentDeleted", "info");
        return BackToIncident(incidentId!.Value, returnUrl);
    }

    /// <summary>Only a local address is followed; otherwise the public page of the incident. The comments tab is opened.</summary>
    private IActionResult BackToIncident(int incidentId, string? returnUrl)
    {
        var target = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : $"/Explore/Details/{incidentId}";
        return LocalRedirect(target.Split('#')[0] + "#comments");
    }
}
