using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// The two orders of the request lists in the institution and admin panels (PROJECT_PLAN 6.5.1):
/// "priority" (default) lists only the open requests, most urgent first, then most supported, newest first among equals;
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
                .OrderByDescending(i => i.Priority).ThenByDescending(i => i.Supports.Count).ThenByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            : query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id);

    public const string StateActive = "active";
    public const string StateSolved = "solved";

    /// <summary>Anything but "solved" means the active requests, so a garbled query string never breaks the page.</summary>
    public static string NormalizeState(string? value) => string.Equals(value, StateSolved, StringComparison.OrdinalIgnoreCase) ? StateSolved : StateActive;

    /// <summary>"Active": the open statuses; "Solved": the closed ones (solved and rejected). Every incident is in exactly one of them.</summary>
    public static IQueryable<Incident> ApplyState(IQueryable<Incident> query, string state)
        => state == StateSolved
            ? query.Where(i => i.Status == IncidentStatus.Solved || i.Status == IncidentStatus.Rejected)
            : query.Where(i => i.Status == IncidentStatus.New || i.Status == IncidentStatus.UnderReview || i.Status == IncidentStatus.InProgress);

    /// <summary>The statuses the status filter offers in a state.</summary>
    public static IEnumerable<IncidentStatus> StatusChoices(string state)
        => Enum.GetValues<IncidentStatus>().Where(s => StatusHelper.IsOpen(s) == (state != StateSolved));
}
