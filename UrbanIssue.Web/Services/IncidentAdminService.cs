using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>
/// Admin side of an incident (PROJECT_PLAN 6.6, 7.3): assign or reassign the institution, change the status, change the
/// visibility, delete the incident and delete a comment. Unlike the institution side, an admin sees every incident, so no
/// institution check is made; every operation still writes its timeline entry and notifications with one SaveChanges.
/// </summary>
public class IncidentAdminService(
    AppDbContext db,
    IncidentHistoryService history,
    NotificationService notifications,
    PhotoStorageService photos,
    TimeProvider time)
{
    /// <summary>All statuses can be set by an admin (the system statuses too, for corrections).</summary>
    public static bool CanChange(IncidentStatus from, IncidentStatus to) => from != to && Enum.IsDefined(to);

    /// <summary>
    /// Sends the incident to an active institution. For an unassigned incident this is the first assignment, otherwise it is a
    /// transfer. The incident goes back to "New" (PROJECT_PLAN 6.3). A closed incident has to be reopened first.
    /// The citizen and the users of the new institution are notified.
    /// </summary>
    public async Task<ManageResult> AssignAsync(
        int incidentId, string adminId, int targetInstitutionId, string? note, CancellationToken ct = default)
    {
        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);
        if (ManagementIsClosed(incident.Status) || incident.InstitutionId == targetInstitutionId)
        {
            return new ManageResult(ManageStatus.InvalidTransition);
        }

        var cleanNote = Clean(note);
        if (cleanNote is { Length: > IncidentManagementService.MaxNoteLength }) return new ManageResult(ManageStatus.InvalidTransition);

        if (!await db.Institutions.AnyAsync(i => i.Id == targetInstitutionId && i.IsActive, ct))
        {
            return new ManageResult(ManageStatus.TargetInvalid);
        }

        var firstAssignment = incident.InstitutionId is null;
        var recipients = await notifications.GetInstitutionUserIdsAsync(targetInstitutionId, ct);

        history.AddTransferred(incident, incident.InstitutionId, targetInstitutionId, adminId, cleanNote);
        incident.InstitutionId = targetInstitutionId;
        incident.RoutedVia = null; // assigned by an admin, not by a rule
        incident.Status = IncidentStatus.New;
        incident.SolvedAt = null;
        incident.UpdatedAt = Now;

        // The first assignment reads "assigned to the responsible institution"; later ones read "transferred"
        var type = firstAssignment ? NotificationType.IncidentAssigned : NotificationType.Transferred;
        notifications.Add([incident.CitizenId], type, incident);
        notifications.Add(recipients, type, incident);

        await db.SaveChangesAsync(ct);
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>Sets any status other than the current one. A rejection needs a note; the solved time follows the status.</summary>
    public async Task<ManageResult> ChangeStatusAsync(
        int incidentId, string adminId, IncidentStatus newStatus, string? note, CancellationToken ct = default)
    {
        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);
        if (!CanChange(incident.Status, newStatus)) return new ManageResult(ManageStatus.InvalidTransition);

        var cleanNote = Clean(note);
        if (cleanNote is { Length: > IncidentManagementService.MaxNoteLength }) return new ManageResult(ManageStatus.InvalidTransition);
        if (newStatus == IncidentStatus.Rejected && cleanNote is null) return new ManageResult(ManageStatus.NoteRequired);

        history.AddStatusChanged(incident, incident.Status, newStatus, adminId, cleanNote);
        incident.Status = newStatus;
        incident.UpdatedAt = Now;
        incident.SolvedAt = newStatus == IncidentStatus.Solved ? Now : null;
        notifications.Add([incident.CitizenId], NotificationType.StatusChanged, incident);
        if (newStatus == IncidentStatus.Solved) await notifications.AddSupportersSolvedAsync(incident, ct);

        await db.SaveChangesAsync(ct);
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>Makes the incident public (visible in Explore) or private (owner, institution and admin only).</summary>
    public async Task<ManageResult> SetVisibilityAsync(int incidentId, bool isPublic, CancellationToken ct = default)
    {
        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);
        if (incident.IsPublic == isPublic) return new ManageResult(ManageStatus.InvalidTransition);

        incident.IsPublic = isPublic;
        incident.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>
    /// Deletes the incident for good. Photos, history, messages, comments, supports and notifications go with it (cascade);
    /// the photo files are removed after the database delete succeeded.
    /// </summary>
    public async Task<ManageResult> DeleteAsync(int incidentId, CancellationToken ct = default)
    {
        var incident = await db.Incidents.Include(i => i.Photos).FirstOrDefaultAsync(i => i.Id == incidentId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);

        var files = incident.Photos.Select(p => p.FilePath).ToList();
        db.Incidents.Remove(incident);
        await db.SaveChangesAsync(ct);

        foreach (var file in files) photos.Delete(file);
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>Deletes one comment. The comment has to belong to the given incident, so ids of other incidents are never touched.</summary>
    public async Task<ManageResult> DeleteCommentAsync(int incidentId, int commentId, CancellationToken ct = default)
    {
        var deleted = await db.Comments.Where(c => c.Id == commentId && c.IncidentId == incidentId).ExecuteDeleteAsync(ct);
        return new ManageResult(deleted == 0 ? ManageStatus.NotFound : ManageStatus.Ok);
    }

    private static bool ManagementIsClosed(IncidentStatus status) => IncidentManagementService.IsClosed(status);

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private DateTime Now => time.GetUtcNow().UtcDateTime;
}
