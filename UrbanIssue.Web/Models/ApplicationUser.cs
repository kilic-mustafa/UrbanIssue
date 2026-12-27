using Microsoft.AspNetCore.Identity;

namespace UrbanIssue.Web.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    /// <summary>Profile picture, relative to wwwroot; null shows the initials.</summary>
    public string? PhotoPath { get; set; }

    /// <summary>Only set for institution users. An institution user belongs to exactly one institution.</summary>
    public int? InstitutionId { get; set; }
    public Institution? Institution { get; set; }

    /// <summary>"tr" or "en".</summary>
    public string PreferredLanguage { get; set; } = "tr";

    /// <summary>Inactive users cannot sign in.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
