using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>
/// In-app notifications. <see cref="Add"/> only adds rows to the shared <see cref="AppDbContext"/>;
/// the caller saves them together with the rest of its work (one SaveChanges = one transaction).
/// </summary>
public class NotificationService(AppDbContext db, TimeProvider time)
{
    /// <summary>Adds one notification per recipient. Duplicates and the acting user (<paramref name="excludeUserId"/>) are skipped.</summary>
    public IReadOnlyList<Notification> Add(IEnumerable<string> userIds, NotificationType type, Incident incident, string? excludeUserId = null)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var created = new List<Notification>();
        foreach (var userId in userIds.Distinct().Where(id => id != excludeUserId))
        {
            var notification = new Notification
            {
                UserId = userId, Type = type, Incident = incident, IsRead = false, CreatedAt = now,
                Status = type == NotificationType.StatusChanged ? incident.Status : null
            };
            incident.Notifications.Add(notification);
            created.Add(notification);
        }
        return created;
    }


    /// <summary>
    /// A solved incident tells the people who supported it (PROJECT_PLAN 6.5.1): one <see cref="NotificationType.SupportedIncidentSolved"/>
    /// per active supporter, the owner excluded. Nothing is added for a private incident, because its public page would answer 404.
    /// The rows are saved by the caller together with the status change.
    /// </summary>
    public async Task AddSupportersSolvedAsync(Incident incident, CancellationToken ct = default)
    {
        if (!incident.IsPublic) return;
        var supporters = await db.Supports
            .Where(s => s.IncidentId == incident.Id && s.UserId != incident.CitizenId && s.User.IsActive)
            .Select(s => s.UserId).ToListAsync(ct);
        Add(supporters, NotificationType.SupportedIncidentSolved, incident);
    }

    /// <summary>Active users of an institution.</summary>
    public Task<List<string>> GetInstitutionUserIdsAsync(int institutionId, CancellationToken ct = default)
        => db.Users.Where(u => u.InstitutionId == institutionId && u.IsActive).Select(u => u.Id).ToListAsync(ct);

    /// <summary>Active SuperAdmin users.</summary>
    public Task<List<string>> GetAdminUserIdsAsync(CancellationToken ct = default)
        => (from user in db.Users
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            join role in db.Roles on userRole.RoleId equals role.Id
            where role.Name == AppRoles.SuperAdmin && user.IsActive
            select user.Id).ToListAsync(ct);

    public Task<int> GetTotalCountAsync(string userId, CancellationToken ct = default)
        => db.Notifications.CountAsync(n => n.UserId == userId, ct);

    /// <summary>Unread "new message" notifications: the badge of the Messages button.</summary>
    public Task<int> GetUnreadMessageCountAsync(string userId, CancellationToken ct = default)
        => db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead && n.Type == NotificationType.NewMessage, ct);

    /// <summary>Opening the conversation of an incident reads its "new message" notifications.</summary>
    public Task<int> MarkIncidentMessagesReadAsync(string userId, int incidentId, CancellationToken ct = default)
        => db.Notifications.Where(n => n.UserId == userId && n.IncidentId == incidentId && n.Type == NotificationType.NewMessage && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);

    public Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default)
        => db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    /// <summary>Newest first. Includes the incident and its category so the text can be built at display time.</summary>
    public Task<List<Notification>> ListAsync(string userId, int page = 1, int pageSize = 20, CancellationToken ct = default)
        => db.Notifications
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize)
            .Include(n => n.Announcement)
            .Include(n => n.Incident).ThenInclude(i => i!.Category)
            .ToListAsync(ct);

    /// <summary>Marks one notification read. Returns null when it does not exist or belongs to someone else.</summary>
    public async Task<Notification?> MarkReadAsync(int notificationId, string userId, CancellationToken ct = default)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);
        if (notification is null) return null;
        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await db.SaveChangesAsync(ct);
        }
        return notification;
    }

    public Task<int> MarkAllReadAsync(string userId, CancellationToken ct = default)
        => db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
}
