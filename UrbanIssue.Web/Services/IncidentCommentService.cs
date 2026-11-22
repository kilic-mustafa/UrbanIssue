using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public enum CommentOutcome
{
    Added,
    Deleted,

    /// <summary>The incident does not exist or is private (nobody can comment on what they cannot see), or the comment is not the user's own.</summary>
    NotFound,

    /// <summary>Empty or too long.</summary>
    Invalid
}

/// <summary>Public comments on public incidents (PROJECT_PLAN 6.5, 6.6). Any citizen can comment, the owner included.</summary>
public class IncidentCommentService(AppDbContext db, NotificationService notifications, TimeProvider time)
{
    public const int MaxLength = 500;

    /// <summary>Adds a comment and tells the owner of the incident (unless the owner wrote it).</summary>
    public async Task<CommentOutcome> AddAsync(string userId, int incidentId, string? body, CancellationToken ct = default)
    {
        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId && i.IsPublic, ct);
        if (incident is null) return CommentOutcome.NotFound;

        var text = body?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxLength) return CommentOutcome.Invalid;

        incident.Comments.Add(new Comment { UserId = userId, Body = text, CreatedAt = time.GetUtcNow().UtcDateTime });
        notifications.Add([incident.CitizenId], NotificationType.NewComment, incident, excludeUserId: userId);

        await db.SaveChangesAsync(ct); // the comment and its notification are saved together
        return CommentOutcome.Added;
    }

    /// <summary>Deletes the user's own comment. Returns the incident it belonged to so the caller can go back to it.</summary>
    public async Task<(CommentOutcome Outcome, int? IncidentId)> DeleteOwnAsync(string userId, int commentId, CancellationToken ct = default)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.UserId == userId, ct);
        if (comment is null) return (CommentOutcome.NotFound, null);

        var incidentId = comment.IncidentId;
        db.Comments.Remove(comment);
        await db.SaveChangesAsync(ct);
        return (CommentOutcome.Deleted, incidentId);
    }
}
