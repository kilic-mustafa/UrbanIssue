namespace UrbanIssue.Web.ViewModels.Messages;

/// <summary>One message of a conversation. <see cref="Who"/> is "you" or the name of the institution (already localized).</summary>
public record ChatMessage(bool IsMine, string Who, string Body, DateTime At);

/// <summary>One line of the list on the left: an active incident that has an institution. <see cref="LastBody"/> null = nothing written yet.</summary>
public record ThreadRow(int IncidentId, string CategoryName, string CategoryIcon, string CategoryTone, string InstitutionName, string? LastBody, DateTime LastAt, bool IsUnread);

/// <summary>The open conversation: the incident, its institution and the messages, oldest first.</summary>
public class ThreadView
{
    public int IncidentId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string? InstitutionLogoPath { get; set; }
    public int InstitutionId { get; set; }
    public List<ChatMessage> Messages { get; set; } = [];
}

/// <summary>The Messages page (PROJECT_PLAN 6.6, 7.1): the list of active incidents and, when one is chosen, its conversation.</summary>
public class MessagesViewModel
{
    public List<ThreadRow> Threads { get; set; } = [];
    public ThreadView? Selected { get; set; }
}
