using System.Text.Json;
using System.Text.Json.Serialization;

namespace UrbanIssue.Web.Data;

// Shape of Data/Seed/demo-data.json (PROJECT_PLAN 11.2). Development only.

public class DemoDataFile
{
    public List<DemoInstitution> Institutions { get; set; } = [];

    /// <summary>Categories (by seed sort order) whose coordinator institution is set.</summary>
    public List<DemoCoordinator> Coordinators { get; set; } = [];
    public List<DemoRule> Rules { get; set; } = [];
    public List<DemoUser> Users { get; set; } = [];
    public List<DemoIncident> Incidents { get; set; } = [];
    public List<DemoComment> Comments { get; set; } = [];
    public List<DemoSupport> Supports { get; set; } = [];
    public List<DemoNotification> Notifications { get; set; } = [];
    public List<DemoContactMessage> ContactMessages { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static DemoDataFile Load(string contentRootPath)
    {
        var path = Path.Combine(contentRootPath, "Data", "Seed", "demo-data.json");
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<DemoDataFile>(stream, JsonOptions)
               ?? throw new InvalidOperationException("demo-data.json is empty.");
    }
}

public class DemoInstitution
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string LogoFile { get; set; } = string.Empty;
    public double CreatedDaysAgo { get; set; }
}

public class DemoCoordinator
{
    public int CategorySortOrder { get; set; }
    public string Institution { get; set; } = string.Empty;
}

public class DemoRule
{
    public int CategorySortOrder { get; set; }

    /// <summary>District name; null = whole city.</summary>
    public string? District { get; set; }
    public string? RoadClass { get; set; }
    public string Institution { get; set; } = string.Empty;
    public double CreatedDaysAgo { get; set; }
}

public class DemoUser
{
    public string Key { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Language { get; set; } = "tr";
    public string? Institution { get; set; }
    public double CreatedDaysAgo { get; set; }
}

public class DemoIncident
{
    /// <summary>Number of the demo photo files (incident-{n}.jpg). Used only to find the files; not stored.</summary>
    public int PhotoNumber { get; set; }

    /// <summary>Optional file name in the demo photo folder for the "before" photo; null = incident-{PhotoNumber}.jpg.</summary>
    public string? PhotoFile { get; set; }

    /// <summary>Optional file name for the "after" photo; null = incident-{PhotoNumber}-after.jpg.</summary>
    public string? AfterPhotoFile { get; set; }
    public string Citizen { get; set; } = string.Empty;
    public int CategorySortOrder { get; set; }
    public string? Institution { get; set; }
    public string Description { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Address { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string? RoadClass { get; set; }
    public string? RoutedVia { get; set; }
    public bool IsPublic { get; set; }
    public string Status { get; set; } = "New";
    public double CreatedDaysAgo { get; set; }
    public double? SolvedDaysAgo { get; set; }
    public bool HasAfterPhoto { get; set; }

    /// <summary>Added after the first demo set: a database seeded earlier receives these on its next start.</summary>
    public bool AddedLater { get; set; }

    /// <summary>File names (in the demo photo folder) of further "before" photos, in order, so some incidents have several photos like in the demo.</summary>
    public List<string> ExtraBeforePhotos { get; set; } = [];
    public int? Rating { get; set; }
    public string? FeedbackComment { get; set; }
    public double? FeedbackDaysAgo { get; set; }
    public List<DemoHistory> History { get; set; } = [];
    public List<DemoMessage> Messages { get; set; } = [];
}

public class DemoHistory
{
    public string Type { get; set; } = string.Empty;
    public double DaysAgo { get; set; }
    public string? OldStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? FromInstitution { get; set; }
    public string? ToInstitution { get; set; }
    public string? Note { get; set; }
    public string User { get; set; } = string.Empty;
}

public class DemoMessage
{
    public bool FromInstitution { get; set; }
    public string Sender { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public double DaysAgo { get; set; }
}

public class DemoComment
{
    public int PhotoNumber { get; set; }
    public string User { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public double DaysAgo { get; set; }
}

public class DemoSupport
{
    public int PhotoNumber { get; set; }
    public string User { get; set; } = string.Empty;
}

public class DemoNotification
{
    public string User { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int PhotoNumber { get; set; }
    public double DaysAgo { get; set; }
    public bool IsRead { get; set; }
}

public class DemoContactMessage
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public double DaysAgo { get; set; }
}
