using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Models;

/// <summary>Maps category + region (+ optional road type) to an institution. Also defines institution responsibility areas.</summary>
public class RoutingRule
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public int CityId { get; set; }
    public City City { get; set; } = null!;

    /// <summary>Null = the whole city.</summary>
    public int? DistrictId { get; set; }
    public District? District { get; set; }

    /// <summary>Null = all road types.</summary>
    public RoadClass? RoadClass { get; set; }
    public int InstitutionId { get; set; }
    public Institution Institution { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
