namespace UrbanIssue.Web.Models.Enums;

/// <summary>Lifecycle of an incident. UnderReview is shown as "İncelemede" / "Under review".</summary>
public enum IncidentStatus
{
    New = 0,
    UnderReview = 1,
    InProgress = 2,
    Solved = 3,
    Rejected = 4
}

/// <summary>Road type found automatically from the location. Never shown to citizens.</summary>
public enum RoadClass
{
    /// <summary>State road (Devlet yolu).</summary>
    State = 0,
    /// <summary>Main street / boulevard (Ana cadde).</summary>
    Main = 1,
    /// <summary>Local street (Ara sokak).</summary>
    Local = 2
}

/// <summary>How the responsible institution of an incident was found.</summary>
public enum RoutingSource
{
    Rule = 0,
    CategoryDefault = 1
}

public enum HistoryType
{
    Created = 0,
    StatusChanged = 1,
    Transferred = 2
}

public enum PhotoType
{
    /// <summary>Added by the citizen.</summary>
    Before = 0,
    /// <summary>Added by the institution when the incident is solved.</summary>
    After = 1
}

public enum NotificationType
{
    /// <summary>A new request arrived for the institution.</summary>
    IncidentAssigned = 0,
    /// <summary>To the citizen: the status was updated.</summary>
    StatusChanged = 1,
    /// <summary>To the citizen and to the new institution.</summary>
    Transferred = 2,
    NewMessage = 3,
    /// <summary>To the incident owner.</summary>
    NewComment = 4,
    /// <summary>To the citizens who supported an incident, when it is solved (not to the owner; PROJECT_PLAN 6.5.1).</summary>
    SupportedIncidentSolved = 5,
    Announcement = 6
}

/// <summary>Identity role names.</summary>
public static class AppRoles
{
    public const string Citizen = "Citizen";
    public const string InstitutionUser = "InstitutionUser";
    public const string SuperAdmin = "SuperAdmin";

    public static readonly string[] All = [Citizen, InstitutionUser, SuperAdmin];
}
