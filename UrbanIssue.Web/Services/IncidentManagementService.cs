using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public enum ManageStatus
{
    Ok,

    /// <summary>The incident does not exist or belongs to another institution (never revealed to the caller).</summary>
    NotFound,

    /// <summary>The change is not allowed from the current status or is a no-op.</summary>
    InvalidTransition,

    NoteRequired,
    PhotoTooLarge,
    PhotoInvalidType,
    TargetInvalid,
    MessageInvalid
}

public record ManageResult(ManageStatus Status)
{
    public bool Succeeded => Status == ManageStatus.Ok;
}

/// <summary>
/// Institution side of an incident (PROJECT_PLAN 6.1, 6.3, 6.6): first review, status changes, transfers and messages.
/// Every method takes the institution of the signed-in user and only touches incidents assigned to it; anything else
/// is reported as NotFound. Each operation writes the incident, its history entry and the notifications with one
/// SaveChanges, so they succeed or fail together.
/// </summary>
public class IncidentManagementService(
    AppDbContext db,
    IncidentHistoryService history,
    NotificationService notifications,
    PhotoStorageService photos,
    TimeProvider time)
{
    public const int MaxNoteLength = 500;
    public const int MaxMessageLength = 1000;

    /// <summary>Statuses an institution may set (PROJECT_PLAN 6.1). New and UnderReview are set by the system.</summary>
    public static readonly IncidentStatus[] SettableStatuses = [IncidentStatus.InProgress, IncidentStatus.Solved, IncidentStatus.Rejected];

    public static bool IsClosed(IncidentStatus status) => status is IncidentStatus.Solved or IncidentStatus.Rejected;

    /// <summary>Whether an institution may move an incident from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool CanChange(IncidentStatus from, IncidentStatus to)
        => from != to && SettableStatuses.Contains(to) && (!IsClosed(from) || to == IncidentStatus.InProgress);

    private Task<Incident?> FindAsync(int incidentId, int institutionId, CancellationToken ct)
        => db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId && i.InstitutionId == institutionId, ct);

    /// <summary>
    /// The first time an institution user opens a new incident it becomes "UnderReview" (history entry + notification to the citizen).
    /// Returns true when the status was changed now.
    /// </summary>
    public async Task<bool> MarkUnderReviewAsync(int incidentId, int institutionId, string userId, CancellationToken ct = default)
    {
        var incident = await FindAsync(incidentId, institutionId, ct);
        if (incident is not { Status: IncidentStatus.New }) return false;

        history.AddStatusChanged(incident, IncidentStatus.New, IncidentStatus.UnderReview, userId);
        incident.Status = IncidentStatus.UnderReview;
        incident.UpdatedAt = Now;
        notifications.Add([incident.CitizenId], NotificationType.StatusChanged, incident);

        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Sets InProgress, Solved or Rejected. A rejection needs a note. A solution may carry an "after" photo and stores the
    /// solved time. A closed incident can only be reopened (InProgress). The citizen gets a timeline entry and a notification.
    /// </summary>
    public async Task<ManageResult> ChangeStatusAsync(
        int incidentId, int institutionId, string userId, IncidentStatus newStatus, string? note, IFormFile? afterPhoto,
        CancellationToken ct = default)
    {
        var incident = await FindAsync(incidentId, institutionId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);
        if (!CanChange(incident.Status, newStatus)) return new ManageResult(ManageStatus.InvalidTransition);

        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleanNote is { Length: > MaxNoteLength }) return new ManageResult(ManageStatus.InvalidTransition);
        if (newStatus == IncidentStatus.Rejected && cleanNote is null) return new ManageResult(ManageStatus.NoteRequired);

        // The photo is saved first so a rejected file changes nothing; it is removed again if the database save fails
        string? photoPath = null;
        if (newStatus == IncidentStatus.Solved && afterPhoto is not null)
        {
            var saved = await photos.SaveIncidentPhotoAsync(afterPhoto, ct);
            if (!saved.Succeeded)
            {
                return new ManageResult(saved.Result == PhotoValidationResult.TooLarge ? ManageStatus.PhotoTooLarge : ManageStatus.PhotoInvalidType);
            }
            photoPath = saved.Path;
        }

        var old = incident.Status;
        history.AddStatusChanged(incident, old, newStatus, userId, cleanNote);
        incident.Status = newStatus;
        incident.UpdatedAt = Now;
        incident.SolvedAt = newStatus == IncidentStatus.Solved ? Now : null;
        if (photoPath is not null)
        {
            incident.Photos.Add(new IncidentPhoto { FilePath = photoPath, Type = PhotoType.After, CreatedAt = Now });
        }
        notifications.Add([incident.CitizenId], NotificationType.StatusChanged, incident);
        if (newStatus == IncidentStatus.Solved) await notifications.AddSupportersSolvedAsync(incident, ct);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            photos.Delete(photoPath);
            throw;
        }
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>Puts a new "after" photo on a solved incident in place of the one(s) it has.</summary>
    public async Task<ManageResult> SetAfterPhotoAsync(int incidentId, int institutionId, IFormFile file, CancellationToken ct = default)
    {
        var incident = await FindAsync(incidentId, institutionId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);
        if (incident.Status != IncidentStatus.Solved) return new ManageResult(ManageStatus.InvalidTransition);

        var saved = await photos.SaveIncidentPhotoAsync(file, ct);
        if (!saved.Succeeded)
        {
            return new ManageResult(saved.Result == PhotoValidationResult.TooLarge ? ManageStatus.PhotoTooLarge : ManageStatus.PhotoInvalidType);
        }

        var old = await AfterPhotosAsync(incidentId, ct);
        db.IncidentPhotos.RemoveRange(old);
        incident.Photos.Add(new IncidentPhoto { FilePath = saved.Path!, Type = PhotoType.After, CreatedAt = Now });
        incident.UpdatedAt = Now;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            photos.Delete(saved.Path);
            throw;
        }
        foreach (var photo in old) photos.Delete(photo.FilePath);
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>Takes the "after" photo(s) off an incident, also off a reopened one; the files go with them.</summary>
    public async Task<ManageResult> RemoveAfterPhotoAsync(int incidentId, int institutionId, CancellationToken ct = default)
    {
        var incident = await FindAsync(incidentId, institutionId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);

        var old = await AfterPhotosAsync(incidentId, ct);
        if (old.Count == 0) return new ManageResult(ManageStatus.InvalidTransition);
        db.IncidentPhotos.RemoveRange(old);
        incident.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
        foreach (var photo in old) photos.Delete(photo.FilePath);
        return new ManageResult(ManageStatus.Ok);
    }

    private Task<List<IncidentPhoto>> AfterPhotosAsync(int incidentId, CancellationToken ct)
        => db.IncidentPhotos.Where(p => p.IncidentId == incidentId && p.Type == PhotoType.After).ToListAsync(ct);

    /// <summary>
    /// Sends an open incident to another active institution. A note is required. The incident leaves this institution's list,
    /// goes back to "New" and the citizen and the users of the new institution are notified.
    /// </summary>
    public async Task<ManageResult> TransferAsync(
        int incidentId, int institutionId, string userId, int targetInstitutionId, string? note, CancellationToken ct = default)
    {
        var incident = await FindAsync(incidentId, institutionId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);
        if (IsClosed(incident.Status)) return new ManageResult(ManageStatus.InvalidTransition);

        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleanNote is null) return new ManageResult(ManageStatus.NoteRequired);
        if (cleanNote.Length > MaxNoteLength) return new ManageResult(ManageStatus.InvalidTransition);

        if (targetInstitutionId == institutionId
            || !await db.Institutions.AnyAsync(i => i.Id == targetInstitutionId && i.IsActive, ct))
        {
            return new ManageResult(ManageStatus.TargetInvalid);
        }

        var recipients = await notifications.GetInstitutionUserIdsAsync(targetInstitutionId, ct);

        history.AddTransferred(incident, institutionId, targetInstitutionId, userId, cleanNote);
        incident.InstitutionId = targetInstitutionId;
        incident.Status = IncidentStatus.New;
        incident.SolvedAt = null;
        incident.UpdatedAt = Now;
        notifications.Add([incident.CitizenId], NotificationType.Transferred, incident);
        notifications.Add(recipients, NotificationType.Transferred, incident);

        await db.SaveChangesAsync(ct);
        return new ManageResult(ManageStatus.Ok);
    }

    /// <summary>The institution answers the citizen (private message). The citizen gets a notification.</summary>
    public async Task<ManageResult> SendMessageAsync(
        int incidentId, int institutionId, string userId, string? body, CancellationToken ct = default)
    {
        var incident = await FindAsync(incidentId, institutionId, ct);
        if (incident is null) return new ManageResult(ManageStatus.NotFound);

        var text = body?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxMessageLength) return new ManageResult(ManageStatus.MessageInvalid);

        incident.Messages.Add(new Message { SenderId = userId, IsFromInstitution = true, Body = text, CreatedAt = Now });
        notifications.Add([incident.CitizenId], NotificationType.NewMessage, incident);

        await db.SaveChangesAsync(ct);
        return new ManageResult(ManageStatus.Ok);
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;
}
