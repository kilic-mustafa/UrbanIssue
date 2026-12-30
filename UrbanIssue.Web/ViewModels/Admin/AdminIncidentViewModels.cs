using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Institution;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.ViewModels.Admin;

// View models of the admin incident, citizen and contact message pages (task E4). Display names and messages are resource keys.
// Record ids never come from a form; the actions read them from the route.

// ---------------- Incident list and map ----------------

/// <summary>One row of the admin incident list. The institution is null while the incident waits in the admin queue.</summary>
public record AdminIncidentRow(
    int Id, string Description, string? CoverPhotoPath, string CategoryName, string CategoryIcon, string CategoryTone,
    string DistrictName, int? InstitutionId, string? InstitutionName, string? InstitutionLogoPath, bool IsPublic,
    IncidentStatus Status, DateTime CreatedAt, int SupportCount,
    IncidentPriority Priority, string? Summary);

/// <summary>The filters of the admin list and map (query string).</summary>
public class AdminIncidentFilterViewModel
{
    public const string TabAll = "all";
    public const string TabUnassigned = "unassigned";

    /// <summary>"all" or "unassigned" (the admin queue).</summary>
    public string Tab { get; init; } = TabAll;
    public int? InstitutionId { get; init; }
    public int? CategoryId { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }

    /// <summary>Request number, or words of the address or description.</summary>
    public string? Query { get; init; }
    public IncidentStatus? Status { get; init; }

    /// <summary>"priority" (default) or "newest" (<see cref="IncidentSort"/>). Only the list page applies it.</summary>
    public string Sort { get; init; } = IncidentSort.Priority;

    /// <summary>"active" (default) or "solved" (<see cref="IncidentSort.StateActive"/>): the open requests or the closed ones.</summary>
    public string State { get; init; } = IncidentSort.StateActive;
    public bool IsSolvedState => State == IncidentSort.StateSolved;

    /// <summary>"list" or "map": which page the filter bar belongs to.</summary>
    public string Mode { get; init; } = "list";

    /// <summary>Number of unassigned incidents (shown on the queue tab, whatever the other filters are).</summary>
    public int UnassignedCount { get; init; }
    public List<SelectListItem> Institutions { get; init; } = [];
    public List<SelectListItem> Categories { get; init; } = [];

    public bool IsUnassignedTab => Tab == TabUnassigned;

    /// <summary>Anything beyond the plain "all" tab is a filter the "clear" link can remove.</summary>
    public bool IsActive => IsUnassignedTab || InstitutionId is not null || CategoryId is not null || Status is not null
        || From is not null || To is not null || Query is not null;

    /// <summary>The status filter offers the statuses of the chosen state.</summary>
    public IEnumerable<IncidentStatus> StatusChoices => IncidentSort.StatusChoices(State);

    public IDictionary<string, string?> ToRouteValues() => new Dictionary<string, string?>
    {
        ["tab"] = IsUnassignedTab ? TabUnassigned : null,
        ["institutionId"] = InstitutionId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["categoryId"] = CategoryId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["status"] = Status?.ToString(),
        ["from"] = From,
        ["to"] = To,
        ["q"] = Query,
        ["sort"] = Sort == IncidentSort.Newest && !IsSolvedState ? Sort : null,
        ["state"] = IsSolvedState ? State : null
    };
}

public class AdminIncidentListViewModel
{
    public PagedList<AdminIncidentRow> Incidents { get; init; } = new();
    public AdminIncidentFilterViewModel Filter { get; init; } = new();
}

public class AdminIncidentMapViewModel
{
    public AdminIncidentFilterViewModel Filter { get; init; } = new();

    /// <summary>JSON data URL with the active filters.</summary>
    public string DataUrl { get; init; } = string.Empty;
    public string DefaultLat { get; init; } = "38.614";
    public string DefaultLng { get; init; } = "27.429";
    public int DefaultZoom { get; init; } = 12;
}

// ---------------- Incident details ----------------

public record CommentItem(int Id, string UserName, string Body, DateTime CreatedAt);

/// <summary>Form "Assign" (bound with the prefix "assignForm").</summary>
public class AssignFormViewModel
{
    [Display(Name = "Manage_TargetInst")]
    public int? InstitutionId { get; set; }

    [StringLength(IncidentManagementService.MaxNoteLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Manage_Note")]
    public string? Note { get; set; }
}

/// <summary>Form "Status" of the admin (bound with the prefix "statusForm"): any status, no photo.</summary>
public class AdminStatusFormViewModel
{
    [Display(Name = "Panel_Col_Status")]
    public IncidentStatus? Status { get; set; }

    [StringLength(IncidentManagementService.MaxNoteLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Manage_Note")]
    public string? Note { get; set; }
}

public class AdminIncidentDetailsViewModel
{
    public IncidentPriority Priority { get; init; }
    public string? Summary { get; init; }

    /// <summary>The AI idea when no routing rule fitted; null when there is none.</summary>
    public string? SuggestedInstitution { get; init; }
    public int Id { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string CategoryIcon { get; init; } = string.Empty;
    public string CategoryTone { get; init; } = "blue";
    public IncidentStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public string Address { get; init; } = string.Empty;
    public string CityName { get; init; } = string.Empty;
    public string DistrictName { get; init; } = string.Empty;
    public string Latitude { get; init; } = string.Empty;
    public string Longitude { get; init; } = string.Empty;

    /// <summary>Set only when some rule of this category depends on the road type (PROJECT_PLAN 5.1, 8.4).</summary>
    public RoadClass? RoadClass { get; init; }
    public bool IsPublic { get; init; }
    public int SupportCount { get; init; }
    public string Description { get; init; } = string.Empty;
    public List<PhotoItem> Photos { get; init; } = [];

    /// <summary>The responsible institution; null while the incident waits in the admin queue.</summary>
    public int? InstitutionId { get; init; }
    public string? InstitutionName { get; init; }
    public string? InstitutionLogoPath { get; init; }

    public string CitizenId { get; init; } = string.Empty;
    public string CitizenName { get; init; } = string.Empty;
    public string CitizenEmail { get; init; } = string.Empty;
    public string? CitizenPhone { get; init; }

    public TimelineViewModel Timeline { get; init; } = new();
    public List<CommentItem> Comments { get; init; } = [];

    /// <summary>Only the number: the messages between the citizen and the institution are private.</summary>
    public int MessageCount { get; init; }

    /// <summary>Active institutions the incident can be assigned to (not the current one).</summary>
    public List<SelectListItem> AssignTargets { get; init; } = [];

    /// <summary>The open tab of the manage card: "assign", "status" or "other".</summary>
    public string Tab { get; set; } = "status";

    public AssignFormViewModel AssignForm { get; set; } = new();
    public AdminStatusFormViewModel StatusForm { get; set; } = new();

    public bool IsClosed => IncidentManagementService.IsClosed(Status);
    public bool IsUnassigned => InstitutionId is null;
    public string StatusTone => Helpers.StatusHelper.Tone(Status);
}

// ---------------- Citizens ----------------

public record CitizenListItem(string Id, string FullName, string Email, string? Phone, int IncidentCount, DateTime CreatedAt, bool IsActive);

public class CitizenListViewModel
{
    public PagedList<CitizenListItem> Citizens { get; init; } = new();

    /// <summary>The search text (name or e-mail).</summary>
    public string? Query { get; init; }
}

public record CitizenIncidentRow(
    int Id, string Description, string? CoverPhotoPath, string CategoryIcon, string CategoryTone, IncidentStatus Status, DateTime CreatedAt);

public class CitizenDetailsViewModel
{
    public string Id { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool IsActive { get; init; }
    public List<CitizenIncidentRow> Incidents { get; init; } = [];

    /// <summary>All incidents of the citizen (the list shows at most the newest 100).</summary>
    public int IncidentCount { get; init; }
}

// ---------------- Contact messages ----------------

public record ContactMessageRow(int Id, string Subject, string Preview, string Name, string Email, bool IsRead, DateTime CreatedAt);

public class ContactMessageListViewModel
{
    public PagedList<ContactMessageRow> Messages { get; init; } = new();
    public int UnreadCount { get; init; }
}

public class ContactMessageDetailsViewModel
{
    public int Id { get; init; }
    public string Subject { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}
