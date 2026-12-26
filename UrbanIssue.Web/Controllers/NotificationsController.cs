using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Notifications;
using Microsoft.Extensions.Localization;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Notifications of the signed-in user: the bell counter, the list (one page for every role; the layout follows the role),
/// opening a notification and "mark all read".
/// </summary>
[Authorize]
public class NotificationsController(NotificationService notifications, AppDbContext db, IStringLocalizer<SharedResource> localizer) : Controller
{
    public const int PageSize = 20;

    /// <summary>The user's notifications, newest first. Opening one (see <see cref="Open"/>) marks it read.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var userId = User.GetUserId()!;
        var total = await notifications.GetTotalCountAsync(userId, ct);
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pageCount);

        var isCitizen = User.IsInRole(AppRoles.Citizen);
        var isAdmin = User.IsInRole(AppRoles.SuperAdmin);
        var rows = (await notifications.ListAsync(userId, page, PageSize, ct)).Select(n =>
        {
            var (icon, tone) = NotificationTextBuilder.Look(n.Type);
            return new NotificationRow(n.Id, NotificationTextBuilder.Text(n, isCitizen, isAdmin, localizer), icon, tone, n.IsRead, n.CreatedAt);
        }).ToList();

        return View(new NotificationListViewModel
        {
            Items = rows, Page = page, PageCount = pageCount, Total = total,
            UnreadCount = await notifications.GetUnreadCountAsync(userId, ct)
        });
    }

    /// <summary>JSON for the bell in the navbar (polled every 60 seconds by notifications.js).</summary>
    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
        => Json(new { count = await notifications.GetUnreadCountAsync(User.GetUserId()!, ct), messages = await notifications.GetUnreadMessageCountAsync(User.GetUserId()!, ct) });

    /// <summary>Marks a notification read and goes to the incident page of the user's role.</summary>
    [HttpGet]
    public async Task<IActionResult> Open(int id, CancellationToken ct)
    {
        var notification = await notifications.MarkReadAsync(id, User.GetUserId()!, ct);
        if (notification is null) return NotFound();
        if (notification.AnnouncementId is int noticeId)
            return LocalRedirect($"/Announcements/Details/{noticeId}");
        if (notification.IncidentId is not int incidentId) return RedirectToAction(nameof(Index));

        // An institution user whose institution no longer has the incident (it was transferred away) is told so instead of getting a 404 page.
        if (User.IsInRole(AppRoles.InstitutionUser))
        {
            var institutionId = User.GetInstitutionId();
            if (!await db.Incidents.AnyAsync(i => i.Id == incidentId && i.InstitutionId == institutionId, ct))
            {
                this.SetToast("Notification_NoAccess", "warn");
                return RedirectToAction(nameof(Index));
            }
        }

        // A supporter is not the owner of the incident, so the owner's page would be a 404: use the public page.
        var target = notification.Type == NotificationType.SupportedIncidentSolved ? $"/Explore/Details/{incidentId}"
            : notification.Type == NotificationType.NewMessage && User.IsInRole(AppRoles.Citizen) ? $"/Messages/Thread/{incidentId}" // the conversation lives on its own page
            : User.IsInRole(AppRoles.SuperAdmin) ? $"/Admin/Incidents/Details/{incidentId}"
            : User.IsInRole(AppRoles.InstitutionUser) ? $"/Institution/Incidents/Details/{incidentId}"
            : $"/Incidents/Details/{incidentId}";
        return LocalRedirect(target);
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(User.GetUserId()!, ct);
        this.SetToast("Notification_AllRead", "info");
        return RedirectToAction(nameof(Index));
    }
}
