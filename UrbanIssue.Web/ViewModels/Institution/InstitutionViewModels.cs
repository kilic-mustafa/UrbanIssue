using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Admin;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.ViewModels.Institution;

// View models of the institution panel (tasks E2 / E3). Display names and messages are resource keys.
// The institution is never part of a model: it comes from the sign-in claim (PROJECT_PLAN 6.7).

/// <summary>One row of the request list.</summary>
public record IncidentRow(
    int Id, string Description, string? CoverPhotoPath, string CategoryName, string CategoryIcon, string CategoryTone,
    string DistrictName, IncidentStatus Status, DateTime CreatedAt, int SupportCount,
    IncidentPriority Priority, string? Summary);

/// <summary>The filters of the list and map pages (query string). Dates are yyyy-MM-dd in the local (Istanbul) time.</summary>
public class IncidentFilterViewModel
{
    public int? CategoryId { get; init; }
    public IncidentStatus? Status { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }

    /// <summary>Request number, or words of the address or description.</summary>
    public string? Query { get; init; }

    /// <summary>"priority" (default) or "newest" (<see cref="IncidentSort"/>). Only the list page applies it.</summary>
    public string Sort { get; init; } = IncidentSort.Priority;

    /// <summary>"active" (default) or "solved" (<see cref="IncidentSort.StateActive"/>): the open requests or the closed ones.</summary>
    public string State { get; init; } = IncidentSort.StateActive;
    public bool IsSolvedState => State == IncidentSort.StateSolved;

    /// <summary>"list" or "map": which page the filter bar belongs to.</summary>
    public string Mode { get; init; } = "list";
    public List<SelectListItem> Categories { get; init; } = [];

    public bool IsActive => CategoryId is not null || Status is not null || From is not null || To is not null || Query is not null;

    /// <summary>The status filter offers the statuses of the chosen state.</summary>
    public IEnumerable<IncidentStatus> StatusChoices => IncidentSort.StatusChoices(State);

    public IDictionary<string, string?> ToRouteValues() => new Dictionary<string, string?>
    {
        ["categoryId"] = CategoryId?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["status"] = Status?.ToString(),
        ["from"] = From,
        ["to"] = To,
        ["q"] = Query,
        ["sort"] = Sort == IncidentSort.Newest && !IsSolvedState ? Sort : null,
        ["state"] = IsSolvedState ? State : null
    };
}

public class IncidentListViewModel
{
    public PagedList<IncidentRow> Incidents { get; init; } = new();
    public IncidentFilterViewModel Filter { get; init; } = new();
    public string InstitutionName { get; init; } = string.Empty;
}

public class IncidentMapViewModel
{
    public IncidentFilterViewModel Filter { get; init; } = new();
    public string InstitutionName { get; init; } = string.Empty;

    /// <summary>JSON data URL with the active filters.</summary>
    public string DataUrl { get; init; } = string.Empty;
    public string DefaultLat { get; init; } = "38.614";
    public string DefaultLng { get; init; } = "27.429";
    public int DefaultZoom { get; init; } = 12;
}

/// <summary>A pin of the map (JSON of /Institution/Incidents/MapData).</summary>
public record MapPin(
    int Id, double Lat, double Lng, string Category, string Icon, string Tone, string Status, string StatusText,
    string Text, string Url);

// ---------------- Details ----------------

public record PhotoItem(string Path, PhotoType Type);

public record MessageItem(string SenderName, bool IsFromInstitution, bool IsMine, string Body, DateTime CreatedAt);

/// <summary>Form "Status" (bound with the prefix "status").</summary>
public class StatusFormViewModel
{
    [Display(Name = "Panel_Col_Status")]
    public IncidentStatus? Status { get; set; }

    [StringLength(IncidentManagementService.MaxNoteLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Manage_Note")]
    public string? Note { get; set; }

    /// <summary>Optional "after" photo, only used when the status is Solved.</summary>
    public IFormFile? AfterPhoto { get; set; }
}

/// <summary>Form "Transfer" (bound with the prefix "transfer").</summary>
public class TransferFormViewModel
{
    [Display(Name = "Manage_TargetInst")]
    public int? TargetInstitutionId { get; set; }

    [StringLength(IncidentManagementService.MaxNoteLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Manage_Note")]
    public string? Note { get; set; }
}

public class IncidentDetailsViewModel
{
    public IncidentPriority Priority { get; init; }
    public string? Summary { get; init; }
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

    /// <summary>Latitude / longitude as invariant text (for the map and for display).</summary>
    public string Latitude { get; init; } = string.Empty;
    public string Longitude { get; init; } = string.Empty;

    /// <summary>Set only when some rule of this category depends on the road type (PROJECT_PLAN 5.1, 8.4).</summary>
    public RoadClass? RoadClass { get; init; }
    public bool IsPublic { get; init; }
    public int SupportCount { get; init; }
    public string Description { get; init; } = string.Empty;
    public List<PhotoItem> Photos { get; init; } = [];

    public string CitizenName { get; init; } = string.Empty;
    public string CitizenEmail { get; init; } = string.Empty;
    public string? CitizenPhone { get; init; }

    public TimelineViewModel Timeline { get; init; } = new();
    public List<MessageItem> Messages { get; init; } = [];
    public List<SelectListItem> TransferTargets { get; init; } = [];

    /// <summary>The open tab of the manage card: "status", "transfer" or "msg".</summary>
    public string Tab { get; set; } = "status";

    public StatusFormViewModel StatusForm { get; set; } = new();
    public TransferFormViewModel TransferForm { get; set; } = new();

    public bool IsClosed => IncidentManagementService.IsClosed(Status);

    public string StatusTone => Helpers.StatusHelper.Tone(Status);
}
