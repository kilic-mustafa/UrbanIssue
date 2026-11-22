namespace UrbanIssue.Web.ViewModels.Shared;

/// <summary>One line of the notification list. The text is already in the language of the page.</summary>
public record NotificationItemViewModel(int Id, string Text, string Icon, string Tone, DateTime CreatedAt, bool IsRead);

public class NotificationListViewModel
{
    public List<NotificationItemViewModel> Items { get; init; } = [];
    public int UnreadCount { get; init; }
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public int TotalCount { get; init; }
    public int From { get; init; }
    public int To { get; init; }
}
