using System.ComponentModel.DataAnnotations;

namespace UrbanIssue.Web.Models;

public class Announcement
{
    public int Id { get; set; }
    public int InstitutionId { get; set; }
    public Institution Institution { get; set; } = null!;
    public int? DistrictId { get; set; }
    public District? District { get; set; }
    [MaxLength(120)] public required string Title { get; set; }
    [MaxLength(1200)] public required string Body { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EndsAt { get; set; }
    [MaxLength(120)] public string? TitleEn { get; set; }
    [MaxLength(1200)] public string? BodyEn { get; set; }
    [MaxLength(48)] public string? DemoKey { get; set; }
    public string DisplayTitle => Helpers.CultureHelper.IsEnglish && !string.IsNullOrWhiteSpace(TitleEn) ? TitleEn : Title;
    public string DisplayBody => Helpers.CultureHelper.IsEnglish && !string.IsNullOrWhiteSpace(BodyEn) ? BodyEn : Body;
    public bool Withdrawn { get; set; }
}

public class DistrictSubscription
{
    [Key] public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public int DistrictId { get; set; }
    public District District { get; set; } = null!;
}
