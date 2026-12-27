using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.ViewModels.Shared;

public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}

/// <summary>Model of the "Coming soon" placeholder page.</summary>
public record ComingSoonViewModel(string TitleKey, bool InPanel, string? CrumbKey = null);

/// <summary>Model of the 403 / 404 / 500 pages.</summary>
public record StatusPageViewModel(int Code);

/// <summary>Institution logo or the initials box when there is no logo (partial _InstitutionLogo).</summary>
public record InstitutionLogoViewModel(string Name, string? LogoPath, int Size = 44, int? Id = null);

/// <summary>Category icon in its tone color, with an optional name (partial _CategoryLine).</summary>
public record CategoryLineViewModel(string Icon, string Tone, string Name);

/// <summary>Photo or a category-icon placeholder when there is no photo (partial _PhotoBox).</summary>
public record PhotoBoxViewModel(string? Path, string CategoryIcon, string CategoryTone, string Alt, string? Tag = null);

/// <summary>Upvote pill: up arrow + count (partial _SupportButton).</summary>
/// <param name="IsClosed">The incident is solved or rejected: the pill stays visible but cannot be clicked (PROJECT_PLAN 6.5).</param>
public record SupportButtonViewModel(int IncidentId, int Count, bool IsSupported, bool Large = false, bool IsClosed = false);

/// <summary>Round avatar with initials (partial _Avatar).</summary>
public record AvatarViewModel(string Name, string? ExtraClass = null, int? Size = null, string? PhotoPath = null);

/// <summary>Empty list screen (partial _EmptyState). Texts are resource keys.</summary>
public record EmptyStateViewModel(string Icon, string TitleKey, string TextKey);

/// <summary>Incident card used in Explore and on the landing page (partial _IssueCard).</summary>
public class IssueCardViewModel
{
    public int Id { get; set; }

    /// <summary>Link target of the card.</summary>
    public string Href { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryIcon { get; set; } = string.Empty;
    public string CategoryTone { get; set; } = "blue";
    public string Description { get; set; } = string.Empty;
    public string DistrictName { get; set; } = string.Empty;
    public string CityName { get; set; } = string.Empty;
    public string? CoverPhotoPath { get; set; }
    public int PhotoCount { get; set; }
    public IncidentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public int SupportCount { get; set; }
    public bool IsSupported { get; set; }
}

/// <summary>Timeline entry (partial _Timeline). Texts are already localized.</summary>
public class TimelineItemViewModel
{
    public string Tone { get; set; } = "blue";
    public string Icon { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    /// <summary>Plain sub line, e.g. "from → ".</summary>
    public string? SubText { get; set; }

    /// <summary>Bold part after <see cref="SubText"/>, e.g. the target institution.</summary>
    public string? SubStrong { get; set; }
    public DateTime At { get; set; }
    public string? Actor { get; set; }
    public string? Note { get; set; }
}

public class TimelineViewModel
{
    /// <summary>Newest first.</summary>
    public List<TimelineItemViewModel> Items { get; set; } = [];
}

/// <summary>Model of the development-only component gallery.</summary>
public class ComponentGalleryViewModel
{
    public List<IssueCardViewModel> Cards { get; set; } = [];
    public TimelineViewModel? Timeline { get; set; }
    public List<InstitutionLogoViewModel> Logos { get; set; } = [];
}

/// <summary>One link of the panel side menu (partial _SideLink). TitleKey is a resource key.</summary>
public record SideLinkViewModel(string Area, string Controller, string Action, string Icon, string TitleKey, bool MessageBadge = false);

/// <summary>Five stars (partial _Stars): the rating to show and whether it can be changed.</summary>
public record StarsViewModel(int Value, bool ReadOnly);


/// <summary>Top of the detail pages (partial _DetailTop): photos and the information panel. <see cref="ExtraPartial"/> is rendered at the end of the panel (the public page puts the reporter and the buttons there).</summary>
public record DetailTopViewModel(UrbanIssue.Web.ViewModels.Incidents.IncidentDetailsViewModel Incident, string BackUrl, string? ExtraPartial = null);

/// <summary>Comments tab (partial _CommentsPanel). <see cref="ReturnUrl"/> is the page the forms come back to.</summary>
public record CommentsPanelViewModel(int IncidentId, IReadOnlyList<UrbanIssue.Web.ViewModels.Incidents.CommentItem> Items, bool CanComment, string ReturnUrl, bool SignedIn = false);

/// <summary>One tab of the detail pages (partial _DetailTabs). <see cref="Count"/> 0 shows no number.</summary>
public record DetailTabViewModel(string Key, string Icon, string Label, int Count = 0);
