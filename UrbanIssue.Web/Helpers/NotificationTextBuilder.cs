using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// The text, icon and tone of a notification, built when the list is shown (PROJECT_PLAN 6.6). The text follows the language of the page;
/// a status-change notification keeps the status it announced (<see cref="Notification.Status"/>), older rows use the current status.
/// Load <c>Incident</c> with its <c>Category</c> first. Shared by the citizen, institution and admin lists.
/// </summary>
public static class NotificationTextBuilder
{
    public static string Text(Notification notification, bool recipientIsCitizen, bool recipientIsAdmin, IStringLocalizer localizer)
    {
        if (notification.Announcement is { } notice)
            return localizer["City_Notices"] + " · " + notice.DisplayTitle;
        var incident = notification.Incident;
        var values = new Dictionary<string, string>
        {
            ["id"] = incident is null ? string.Empty : "#" + incident.Id,
            ["cat"] = incident?.Category is null ? string.Empty : StatusHelper.CategoryName(incident.Category),
            ["status"] = incident is null ? string.Empty : localizer[StatusHelper.ResourceKey(notification.Status ?? incident.Status)].Value
        };

        var key = notification.Type switch
        {
            NotificationType.IncidentAssigned when recipientIsAdmin => incident?.InstitutionId is not null ? "Notification_AssignedAdmin" : "Notification_Unassigned",
            NotificationType.IncidentAssigned when recipientIsCitizen => "Notification_AssignedCitizen",
            NotificationType.IncidentAssigned => "Notification_Assigned",
            NotificationType.Transferred => recipientIsCitizen ? "Notification_TransferredCitizen" : "Notification_TransferredInst",
            NotificationType.SupportedIncidentSolved => "Notification_SupportedSolved",
            _ => "Notification_" + notification.Type
        };
        return localizer.Named(key, values);
    }

    /// <summary>Bootstrap icon and theme tone of the type.</summary>
    public static (string Icon, string Tone) Look(NotificationType type) => type switch
    {
        NotificationType.Announcement => ("bi-megaphone-fill", "blue"),
        NotificationType.IncidentAssigned => ("bi-inbox-fill", "blue"),
        NotificationType.StatusChanged => ("bi-arrow-repeat", "violet"),
        NotificationType.Transferred => ("bi-arrow-left-right", "sun"),
        NotificationType.NewMessage => ("bi-chat-dots-fill", "mint"),
        NotificationType.NewComment => ("bi-chat-quote-fill", "coral"),
        _ => ("bi-arrow-up-circle-fill", "mint") // SupportedIncidentSolved
    };
}
