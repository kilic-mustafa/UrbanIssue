namespace UrbanIssue.Web.Models;

public class Institution
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }

    /// <summary>Relative path under wwwroot, e.g. "uploads/logos/{guid}.png". Empty: initials are shown instead.</summary>
    public string? LogoPath { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ApplicationUser> Users { get; set; } = [];
    public List<RoutingRule> RoutingRules { get; set; } = [];
}
