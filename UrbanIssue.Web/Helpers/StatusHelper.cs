using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

/// <summary>Presentation details of incident statuses and categories (PROJECT_PLAN 8.1).</summary>
public static class StatusHelper
{
    public static string Icon(IncidentStatus status) => status switch
    {
        IncidentStatus.New => "bi-stars",
        IncidentStatus.UnderReview => "bi-eye",
        IncidentStatus.InProgress => "bi-hourglass-split",
        IncidentStatus.Solved => "bi-check2-circle",
        _ => "bi-x-circle"
    };

    /// <summary>Theme tone key: blue, violet, sun, mint, coral.</summary>
    public static string Tone(IncidentStatus status) => status switch
    {
        IncidentStatus.New => "blue",
        IncidentStatus.UnderReview => "violet",
        IncidentStatus.InProgress => "sun",
        IncidentStatus.Solved => "mint",
        _ => "coral"
    };

    /// <summary>Resource key, e.g. Status_UnderReview.</summary>
    public static string ResourceKey(IncidentStatus status) => "Status_" + status;

    public static bool IsOpen(IncidentStatus status)
        => status is IncidentStatus.New or IncidentStatus.UnderReview or IncidentStatus.InProgress;

    public static string CategoryName(Category category)
        => CultureHelper.IsEnglish ? category.NameEn : category.NameTr;

    /// <summary>"Ahmet Yılmaz" becomes "Ahmet Y." (names shown publicly).</summary>
    public static string ShortName(string? fullName)
    {
        var parts = (fullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 ? $"{parts[0]} {parts[^1][0]}." : parts.FirstOrDefault() ?? string.Empty;
    }

    public static string Initials(string? name)
    {
        var letters = (name ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0]));
        var result = string.Concat(letters);
        return result.Length == 0 ? "?" : result;
    }

    private static readonly string[] AvatarTones = ["blue", "mint", "violet", "sun", "coral"];

    public static string AvatarTone(string? name)
    {
        var hash = (name ?? string.Empty).Sum(c => c);
        return AvatarTones[hash % AvatarTones.Length];
    }
}
