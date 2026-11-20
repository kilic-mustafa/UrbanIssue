namespace UrbanIssue.Web.ViewModels.Notifications;

/// <summary>One line of the list. <see cref="Text"/> is already localized.</summary>
public record NotificationRow(int Id, string Text, string Icon, string Tone, bool IsRead, DateTime CreatedAt);

/// <summary>The notification list of the signed-in user (PROJECT_PLAN 6.6, 7.1).</summary>
public class NotificationListViewModel
{
    public List<NotificationRow> Items { get; set; } = [];
    public int UnreadCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageCount { get; set; } = 1;
    public int Total { get; set; }
}
