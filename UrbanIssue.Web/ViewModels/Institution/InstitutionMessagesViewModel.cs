using UrbanIssue.Web.ViewModels.Messages;

namespace UrbanIssue.Web.ViewModels.Institution;

/// <summary>One line of the list on the left: an incident of the institution that is active, or closed with a conversation (read-only).</summary>
public record InstitutionThreadRow(int IncidentId, string CategoryName, string CategoryIcon, string CategoryTone, string CitizenName, string? LastBody, DateTime LastAt, bool IsUnread, bool IsClosed);

/// <summary>The open conversation with the citizen who reported the incident (oldest message first).</summary>
public class InstitutionThreadView
{
    public int IncidentId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CitizenName { get; set; } = string.Empty;

    /// <summary>The incident is solved or rejected: the conversation can be read but not continued.</summary>
    public bool IsClosed { get; set; }

    /// <summary><see cref="ChatMessage.IsMine"/> = written by the institution (shown on the right).</summary>
    public List<ChatMessage> Messages { get; set; } = [];
}

/// <summary>The Messages page of the institution panel (PROJECT_PLAN 6.6): incidents of the institution on the left, the chosen conversation on the right.</summary>
public class InstitutionMessagesViewModel
{
    public List<InstitutionThreadRow> Threads { get; set; } = [];
    public InstitutionThreadView? Selected { get; set; }
}
