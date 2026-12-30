using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Models;

public class Incident
{
    public int Id { get; set; }
    public string CitizenId { get; set; } = string.Empty;
    public ApplicationUser Citizen { get; set; } = null!;
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    /// <summary>Null = no rule found, waiting in the admin queue.</summary>
    public int? InstitutionId { get; set; }
    public Institution? Institution { get; set; }
    public string Description { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Address { get; set; } = string.Empty;
    public int CityId { get; set; }
    public City City { get; set; } = null!;
    public int DistrictId { get; set; }
    public District District { get; set; } = null!;

    /// <summary>Found from the location; never shown to citizens. Null = could not be determined.</summary>
    public RoadClass? RoadClass { get; set; }

    /// <summary>Null = not assigned / assigned by an admin.</summary>
    public RoutingSource? RoutedVia { get; set; }
    public bool IsPublic { get; set; } = true;

    /// <summary>Suggested by the AI, or by word rules when it does not answer; the staff can change it.</summary>
    public IncidentPriority Priority { get; set; } = IncidentPriority.Normal;

    /// <summary>A person chose the priority: the AI no longer overwrites it.</summary>
    public bool PriorityByStaff { get; set; }

    /// <summary>Short AI summary of a long description, for the staff.</summary>
    public string? Summary { get; set; }

    /// <summary>The AI's idea for the institution when no routing rule fitted; the admin decides.</summary>
    public int? SuggestedInstitutionId { get; set; }
    public IncidentStatus Status { get; set; } = IncidentStatus.New;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SolvedAt { get; set; }

    /// <summary>1-5, only after the incident is solved.</summary>
    public int? Rating { get; set; }
    public string? FeedbackComment { get; set; }

    /// <summary>The citizen allowed the comment to be shown on the landing page with their shortened name.</summary>
    public bool FeedbackShared { get; set; }
    public DateTime? FeedbackAt { get; set; }

    public List<IncidentPhoto> Photos { get; set; } = [];
    public List<IncidentHistory> History { get; set; } = [];
    public List<Message> Messages { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<Support> Supports { get; set; } = [];
    public List<Notification> Notifications { get; set; } = [];
}
