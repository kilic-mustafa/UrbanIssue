using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// The two orders of the request lists in the institution and admin panels (PROJECT_PLAN 6.5.1):
/// "priority" (default) lists only the open requests, most supported first, newest first among equals;
/// "newest" lists every status, newest first. The same code serves both panels so they cannot drift apart.
/// </summary>
public static class IncidentSort
{
    public const string Priority = "priority";
    public const string Newest = "newest";

    /// <summary>Anything but "newest" means the default order, so a garbled query string never breaks the list.</summary>
    public static string Normalize(string? value) => string.Equals(value, Newest, StringComparison.OrdinalIgnoreCase) ? Newest : Priority;

    public static IQueryable<Incident> Apply(IQueryable<Incident> query, string sort)
        => sort == Priority
            ? query.Where(i => i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress)
                .OrderByDescending(i => i.Supports.Count).ThenByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            : query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id);

    /// <summary>The statuses the status filter offers: only the open ones while the list is in the priority order.</summary>
    public static IEnumerable<IncidentStatus> StatusChoices(string sort)
        => Enum.GetValues<IncidentStatus>().Where(s => sort != Priority || StatusHelper.IsOpen(s));
}
