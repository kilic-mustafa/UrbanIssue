namespace UrbanIssue.Web.ViewModels.Messages;

/// <summary>One message of a conversation. <see cref="Who"/> is "you" or the name of the institution (already localized).</summary>
public record ChatMessage(bool IsMine, string Who, string Body, DateTime At);

/// <summary>One line of the list on the left: an active incident that has an institution, or a closed one that has a conversation (read-only). <see cref="LastBody"/> null = nothing written yet.</summary>
public record ThreadRow(int IncidentId, string CategoryName, string CategoryIcon, string CategoryTone, string InstitutionName, string? LastBody, DateTime LastAt, bool IsUnread, bool IsClosed);

/// <summary>The open conversation: the incident, its institution and the messages, oldest first.</summary>
public class ThreadView
{
    public int IncidentId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string? InstitutionLogoPath { get; set; }
    public int InstitutionId { get; set; }

    /// <summary>The incident is solved or rejected: the conversation can be read but not continued.</summary>
    public bool IsClosed { get; set; }
    public List<ChatMessage> Messages { get; set; } = [];
}

/// <summary>The Messages page (PROJECT_PLAN 6.6, 7.1): the list of active incidents and, when one is chosen, its conversation.</summary>
public class MessagesViewModel
{
    public List<ThreadRow> Threads { get; set; } = [];
    public List<UrbanIssue.Web.Models.AssistantTurn>? AssistantHistory { get; set; }
    public ThreadView? Selected { get; set; }
}
