using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Notifications of the signed-in user, for every role (citizens, institution staff, admins).
/// The list shows the newest first, 20 per page; the text is built per role at display time (<see cref="NotificationText"/>).
/// </summary>
[Authorize]
public class NotificationsController(NotificationService notifications, AppDbContext db, IStringLocalizer<SharedResource> L) : Controller
{
    private const int PageSize = 20;

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var userId = User.GetUserId()!;
        var total = await db.Notifications.CountAsync(n => n.UserId == userId, ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var current = Math.Clamp(page, 1, pages);

        var items = (await notifications.ListAsync(userId, current, PageSize, ct))
            .Select(n =>
            {
                var (icon, tone) = NotificationText.Style(n.Type);
                return new NotificationItemViewModel(n.Id, NotificationText.Build(n, User, L), icon, tone, n.CreatedAt, n.IsRead);
            })
            .ToList();

        return View(new NotificationListViewModel
        {
            Items = items,
            UnreadCount = await notifications.GetUnreadCountAsync(userId, ct),
            Page = current,
            TotalPages = pages,
            TotalCount = total,
            From = total == 0 ? 0 : (current - 1) * PageSize + 1,
            To = Math.Min(total, current * PageSize)
        });
    }

    /// <summary>JSON for the bell in the navbar (polled every 60 seconds by notifications.js).</summary>
    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
        => Json(new { count = await notifications.GetUnreadCountAsync(User.GetUserId()!, ct) });

    /// <summary>
    /// Marks a notification read and goes to the incident page of the user's role. An institution user whose institution
    /// no longer has the incident (it was transferred away) is told so instead of getting a 404 page.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Open(int id, CancellationToken ct)
    {
        var notification = await notifications.MarkReadAsync(id, User.GetUserId()!, ct);
        if (notification is null) return NotFound();
        if (notification.IncidentId is not int incidentId) return RedirectToAction(nameof(Index));

        if (User.IsInRole(AppRoles.InstitutionUser))
        {
            var institutionId = User.GetInstitutionId();
            if (!await db.Incidents.AnyAsync(i => i.Id == incidentId && i.InstitutionId == institutionId, ct))
            {
                this.SetToast("Notif_NoAccess", "warn");
                return RedirectToAction(nameof(Index));
            }
        }

        var target = User.IsInRole(AppRoles.SuperAdmin) ? $"/Admin/Incidents/Details/{incidentId}"
            : User.IsInRole(AppRoles.InstitutionUser) ? $"/Institution/Incidents/Details/{incidentId}"
            : $"/Incidents/Details/{incidentId}";
        return LocalRedirect(target);
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(User.GetUserId()!, ct);
        this.SetToast("Notif_AllRead", "info");
        return RedirectToAction(nameof(Index));
    }
}
