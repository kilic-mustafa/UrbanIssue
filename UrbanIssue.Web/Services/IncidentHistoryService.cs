using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>
/// Adds entries to the incident timeline. Both the citizen side and the panels call it.
/// The methods only add rows to the incident; the caller saves them with the rest of its work.
/// </summary>
public class IncidentHistoryService(TimeProvider time)
{
    /// <summary>First entry. <paramref name="routedTo"/> is the institution the incident was sent to (null = admin queue).</summary>
    public IncidentHistory AddCreated(Incident incident, string userId, int? routedTo)
        => Add(incident, new IncidentHistory { Type = HistoryType.Created, UserId = userId, ToInstitutionId = routedTo });

    public IncidentHistory AddStatusChanged(Incident incident, IncidentStatus oldStatus, IncidentStatus newStatus, string userId, string? note = null)
        => Add(incident, new IncidentHistory
        {
            Type = HistoryType.StatusChanged,
            OldStatus = oldStatus,
            NewStatus = newStatus,
            UserId = userId,
            Note = Clean(note)
        });

    /// <summary>A transfer resets the status to New. <paramref name="fromInstitutionId"/> is null when an admin assigns an unassigned incident.</summary>
    public IncidentHistory AddTransferred(Incident incident, int? fromInstitutionId, int toInstitutionId, string userId, string? note = null)
        => Add(incident, new IncidentHistory
        {
            Type = HistoryType.Transferred,
            OldStatus = incident.Status,
            NewStatus = IncidentStatus.New,
            FromInstitutionId = fromInstitutionId,
            ToInstitutionId = toInstitutionId,
            UserId = userId,
            Note = Clean(note)
        });

    private IncidentHistory Add(Incident incident, IncidentHistory entry)
    {
        entry.CreatedAt = time.GetUtcNow().UtcDateTime;
        incident.History.Add(entry);
        return entry;
    }

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
