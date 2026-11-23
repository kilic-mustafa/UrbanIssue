using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.ViewModels.Incidents;

/// <summary>One row of "Sorunlar".</summary>
public record MyIncidentRow(
    int Id, string Description, IncidentStatus Status, bool IsPublic,
    string CategoryName, string CategoryIcon, string CategoryTone,
    string? InstitutionName, DateTime UpdatedAt, string? CoverPhotoPath);

/// <summary>"Sorunlar" list: status filter with counts, one page of rows, paging (PROJECT_PLAN 7.1, 8.3).</summary>
public class MyIncidentsViewModel
{
    public string FirstName { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int OpenCount { get; set; }

    /// <summary>The selected filter; null = all.</summary>
    public IncidentStatus? Status { get; set; }

    /// <summary>Number of incidents per status (every status present, zero included).</summary>
    public Dictionary<IncidentStatus, int> StatusCounts { get; set; } = [];

    public List<MyIncidentRow> Items { get; set; } = [];
    public int Page { get; set; } = 1;
    public int PageCount { get; set; } = 1;

    /// <summary>Incidents that match the filter, over all pages.</summary>
    public int FilteredCount { get; set; }
    public int From { get; set; }
    public int To { get; set; }
}

/// <summary>A photo of the details header and the full-screen viewer.</summary>
public record DetailPhoto(string Path, bool IsAfter);

/// <summary>A public comment. <see cref="Author"/> is the short name ("Elif Y."); <see cref="IsByOwner"/> marks the owner of the incident, <see cref="IsMine"/> the signed-in user.</summary>
public record CommentItem(int Id, string Author, bool IsByOwner, bool IsMine, string Body, DateTime At);

/// <summary>Incident details of its owner (PROJECT_PLAN 8.3). Never carries the road class.</summary>
public class IncidentDetailsViewModel
{
    public int Id { get; set; }
    public IncidentStatus Status { get; set; }
    public bool IsPublic { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryIcon { get; set; } = string.Empty;
    public string CategoryTone { get; set; } = "blue";
    public string Description { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string StatusTone => UrbanIssue.Web.Helpers.StatusHelper.Tone(Status);

    /// <summary>Short name of the citizen who reported it, first item of the info line (own page: the user themself).</summary>
    public string? ReporterName { get; set; }

    /// <summary>1–5, set once after the incident is solved.</summary>
    public int? Rating { get; set; }
    public string? FeedbackComment { get; set; }

    /// <summary>Null = still in the admin queue.</summary>
    public string? InstitutionName { get; set; }
    public string? InstitutionLogoPath { get; set; }
    public int? InstitutionId { get; set; }

    /// <summary>Before photos first, then after photos: the order of the viewer.</summary>
    public List<DetailPhoto> Photos { get; set; } = [];
    public TimelineViewModel Timeline { get; set; } = new();

    /// <summary>Public comments, oldest first. Only public incidents have a comments tab.</summary>
    public List<CommentItem> Comments { get; set; } = [];

    /// <summary>The own page offers "Send message": an institution is assigned and the incident is open or already has a conversation.</summary>
    public bool CanMessage { get; set; }

    /// <summary>Cards of similar public incidents (public page only; empty on the own page).</summary>
    public List<UrbanIssue.Web.ViewModels.Shared.IssueCardViewModel> Similar { get; set; } = [];

    /// <summary>The signed-in viewer is the citizen who reported it.</summary>
    public bool IsOwner { get; set; }

    /// <summary>The signed-in viewer has supported it.</summary>
    public bool IsSupported { get; set; }

    /// <summary>How many citizens support the incident (public incidents only).</summary>
    public int SupportCount { get; set; }

    public DetailPhoto? FirstBefore => Photos.FirstOrDefault(p => !p.IsAfter);
    public DetailPhoto? FirstAfter => Photos.FirstOrDefault(p => p.IsAfter);
}
