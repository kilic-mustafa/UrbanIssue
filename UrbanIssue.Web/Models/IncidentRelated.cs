using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Models;

public class IncidentPhoto
{
    public int Id { get; set; }
    public int IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;

    /// <summary>Relative path under wwwroot, e.g. "uploads/incidents/2026/11/{guid}.jpg".</summary>
    public string FilePath { get; set; } = string.Empty;
    public PhotoType Type { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Source of the incident timeline.</summary>
public class IncidentHistory
{
    public int Id { get; set; }
    public int IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public HistoryType Type { get; set; }
    public IncidentStatus? OldStatus { get; set; }
    public IncidentStatus? NewStatus { get; set; }

    /// <summary>Set on transfers. On a Created entry only ToInstitutionId is set (the institution the incident was routed to).</summary>
    public int? FromInstitutionId { get; set; }
    public Institution? FromInstitution { get; set; }
    public int? ToInstitutionId { get; set; }
    public Institution? ToInstitution { get; set; }

    /// <summary>Explanation visible to the citizen.</summary>
    public string? Note { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Private conversation between the incident owner and the assigned institution.</summary>
public class Message
{
    public int Id { get; set; }
    public int IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public string SenderId { get; set; } = string.Empty;
    public ApplicationUser Sender { get; set; } = null!;
    public bool IsFromInstitution { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Public comment on an incident in Explore.</summary>
public class Comment
{
    public int Id { get; set; }
    public int IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>"I am affected too" mark (upvote). Composite key: (IncidentId, UserId).</summary>
public class Support
{
    public int IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>In-app notification. The text is not stored; it is built at display time from Type and the incident.</summary>
public class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int? AnnouncementId { get; set; }
    public Announcement? Announcement { get; set; }
    public NotificationType Type { get; set; }
    public int? IncidentId { get; set; }
    public Incident? Incident { get; set; }

    /// <summary>The status an incident moved to (status-change notifications only), so the text keeps saying what happened then. Null: the current status is used.</summary>
    public IncidentStatus? Status { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ContactMessage
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
