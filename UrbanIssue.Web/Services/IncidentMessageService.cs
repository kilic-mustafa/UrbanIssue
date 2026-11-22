using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public enum SendMessageOutcome
{
    Sent,

    /// <summary>The incident does not exist or is not the sender's (PROJECT_PLAN 6.7): the caller answers 404.</summary>
    NotFound,

    /// <summary>The incident has no institution yet, so there is nobody to write to.</summary>
    NoInstitution,

    /// <summary>The incident is solved or rejected: the conversation is over.</summary>
    Closed,

    /// <summary>The text is empty or too long.</summary>
    Invalid
}

/// <summary>
/// The private conversation between the owner of an incident and the institution it is assigned to (PROJECT_PLAN 6.6).
/// This part is the citizen's side: it saves the message and tells the users of the institution.
/// </summary>
public class IncidentMessageService(AppDbContext db, NotificationService notifications, TimeProvider time)
{
    public const int MaxLength = 1000;

    public async Task<SendMessageOutcome> SendFromCitizenAsync(string citizenId, int incidentId, string? body, CancellationToken ct = default)
    {
        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId && i.CitizenId == citizenId, ct);
        if (incident is null) return SendMessageOutcome.NotFound;
        if (incident.InstitutionId is not int institutionId) return SendMessageOutcome.NoInstitution;
        if (!StatusHelper.IsOpen(incident.Status)) return SendMessageOutcome.Closed;

        var text = body?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxLength) return SendMessageOutcome.Invalid;

        var now = time.GetUtcNow().UtcDateTime;
        incident.Messages.Add(new Message { SenderId = citizenId, IsFromInstitution = false, Body = text, CreatedAt = now });
        notifications.Add(await notifications.GetInstitutionUserIdsAsync(institutionId, ct), NotificationType.NewMessage, incident, excludeUserId: citizenId);

        await db.SaveChangesAsync(ct); // the message and its notifications are saved together
        return SendMessageOutcome.Sent;
    }
}
