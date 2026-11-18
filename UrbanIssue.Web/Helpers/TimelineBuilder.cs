using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// Builds the timeline view model of an incident from its history (partial _Timeline).
/// Load <c>History</c> with <c>User</c> (+ <c>User.Institution</c>), <c>FromInstitution</c> and <c>ToInstitution</c> first.
/// </summary>
public static class TimelineBuilder
{
    public static TimelineViewModel Build(Incident incident, IStringLocalizer localizer, bool showNotes)
    {
        var items = incident.History
            .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id)
            .Select(h => ToItem(incident, h, localizer, showNotes))
            .ToList();
        return new TimelineViewModel { Items = items };
    }

    private static TimelineItemViewModel ToItem(Incident incident, IncidentHistory h, IStringLocalizer localizer, bool showNotes)
    {
        var item = new TimelineItemViewModel
        {
            At = h.CreatedAt,
            Note = showNotes ? h.Note : null
        };

        switch (h.Type)
        {
            case HistoryType.Created:
                item.Tone = "blue";
                item.Icon = "bi-send-fill";
                item.Title = localizer["History_Created"];
                item.SubText = h.ToInstitution is null
                    ? localizer["History_Unrouted"]
                    : localizer.Named("History_RoutedTo", new { inst = h.ToInstitution.Name })
                      + (incident.RoutedVia == RoutingSource.CategoryDefault ? " · " + localizer["History_ViaDefault"] : string.Empty);
                break;

            case HistoryType.Transferred:
                item.Tone = "sun";
                item.Icon = "bi-arrow-left-right";
                item.Title = localizer[h.FromInstitutionId is null ? "History_AdminAssigned" : "History_Transferred"];
                item.SubText = h.FromInstitution is null ? null : $"{h.FromInstitution.Name} → ";
                item.SubStrong = h.ToInstitution?.Name;
                item.Actor = Actor(incident, h, localizer);
                break;

            default:
                var status = h.NewStatus ?? IncidentStatus.New;
                item.Tone = StatusHelper.Tone(status);
                item.Icon = StatusHelper.Icon(status);
                var reopened = h.OldStatus is IncidentStatus.Solved or IncidentStatus.Rejected && status == IncidentStatus.InProgress;
                item.Title = reopened
                    ? localizer["History_Reopened"]
                    : localizer.Named("History_StatusTo", new { status = localizer[StatusHelper.ResourceKey(status)].Value });
                if (status == IncidentStatus.UnderReview && string.IsNullOrWhiteSpace(h.Note))
                {
                    item.SubText = localizer["History_UnderReviewAuto"];
                }
                item.Actor = Actor(incident, h, localizer);
                break;
        }

        return item;
    }

    private static string? Actor(Incident incident, IncidentHistory h, IStringLocalizer localizer)
    {
        var user = h.User;
        if (user is null) return null;
        if (user.Institution is not null) return user.Institution.Name;
        if (user.InstitutionId is not null) return localizer["Role_InstitutionUser"];
        return user.Id == incident.CitizenId ? StatusHelper.ShortName(user.FullName) : localizer["Role_SuperAdmin"];
    }
}
