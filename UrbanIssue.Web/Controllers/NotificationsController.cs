using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Notifications of the signed-in user. The list page is built in tasks M2 / E3;
/// the unread counter (bell) and the open / mark-all actions work already.
/// </summary>
[Authorize]
public class NotificationsController(NotificationService notifications) : Controller
{
    public IActionResult Index() => this.ComingSoon("Nav_Notifications");

    /// <summary>JSON for the bell in the navbar (polled every 60 seconds by notifications.js).</summary>
    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
        => Json(new { count = await notifications.GetUnreadCountAsync(User.GetUserId()!, ct) });

    /// <summary>Marks a notification read and goes to the incident page of the user's role.</summary>
    [HttpGet]
    public async Task<IActionResult> Open(int id, CancellationToken ct)
    {
        var notification = await notifications.MarkReadAsync(id, User.GetUserId()!, ct);
        if (notification is null) return NotFound();
        if (notification.IncidentId is not int incidentId) return RedirectToAction(nameof(Index));

        // A supporter is not the owner of the incident, so the owner's page would be a 404: use the public page.
        var target = notification.Type == NotificationType.SupportedIncidentSolved ? $"/Explore/Details/{incidentId}"
            : User.IsInRole(AppRoles.SuperAdmin) ? $"/Admin/Incidents/Details/{incidentId}"
            : User.IsInRole(AppRoles.InstitutionUser) ? $"/Institution/Incidents/Details/{incidentId}"
            : $"/Incidents/Details/{incidentId}";
        return LocalRedirect(target);
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(User.GetUserId()!, ct);
        return RedirectToAction(nameof(Index));
    }
}
