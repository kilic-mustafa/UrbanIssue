using System.Security.Claims;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// Builds the text and the look of a notification at display time (PROJECT_PLAN 5.1: the text is not stored).
/// The same type reads differently for the three roles: "a new request was assigned to your institution" for the
/// institution staff, "an incident could not be assigned" for the admins, "your incident was transferred" for the citizen.
/// Load the notification with its <c>Incident</c> and the incident's <c>Category</c> first.
/// </summary>
public static class NotificationText
{
    public static string Build(Notification notification, ClaimsPrincipal recipient, IStringLocalizer localizer)
    {
        var incident = notification.Incident;
        var values = new
        {
            id = notification.IncidentId is int id ? "#" + id : string.Empty,
            cat = incident?.Category is { } category ? StatusHelper.CategoryName(category) : string.Empty,
            status = incident is null ? string.Empty : localizer[StatusHelper.ResourceKey(incident.Status)].Value
        };

        var isAdmin = recipient.IsInRole(AppRoles.SuperAdmin);
        var isCitizen = !isAdmin && !recipient.IsInRole(AppRoles.InstitutionUser);

        var key = notification.Type switch
        {
            NotificationType.IncidentAssigned when isAdmin => incident?.InstitutionId is null ? "Notif_Unassigned" : "Notif_AssignedAdmin",
            NotificationType.IncidentAssigned when isCitizen => "Notif_AssignedCitizen",
            NotificationType.IncidentAssigned => "Notif_Assigned",
            NotificationType.Transferred => isCitizen ? "Notif_TransferredCitizen" : "Notif_TransferredInst",
            NotificationType.StatusChanged => "Notif_StatusChanged",
            NotificationType.NewMessage => "Notif_NewMessage",
            NotificationType.NewComment => "Notif_NewComment",
            _ => "Notif_StatusChanged"
        };
        return localizer.Named(key, values);
    }

    /// <summary>Bootstrap icon and theme tone of a notification type.</summary>
    public static (string Icon, string Tone) Style(NotificationType type) => type switch
    {
        NotificationType.IncidentAssigned => ("bi-inbox-fill", "blue"),
        NotificationType.StatusChanged => ("bi-arrow-repeat", "violet"),
        NotificationType.Transferred => ("bi-arrow-left-right", "sun"),
        NotificationType.NewMessage => ("bi-chat-dots-fill", "mint"),
        NotificationType.NewComment => ("bi-chat-quote-fill", "coral"),
        _ => ("bi-bell-fill", "blue")
    };
}
