using System.Security.Claims;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

public static class AppClaimTypes
{
    public const string InstitutionId = "urbanissue:institution_id";
    public const string FullName = "urbanissue:full_name";
    public const string Photo = "urbanissue:photo";
}

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>Institution of an institution user; null for everyone else. Always read from the claim, never from a request.</summary>
    public static int? GetInstitutionId(this ClaimsPrincipal user)
        => int.TryParse(user.FindFirstValue(AppClaimTypes.InstitutionId), out var id) ? id : null;

    public static string GetFullName(this ClaimsPrincipal user)
        => user.FindFirstValue(AppClaimTypes.FullName) ?? user.Identity?.Name ?? string.Empty;

    public static string? GetPhotoPath(this ClaimsPrincipal user) => user.FindFirstValue(AppClaimTypes.Photo);

    /// <summary>Home page of a user after sign in, by role.</summary>
    public static string GetHomePath(this ClaimsPrincipal user)
    {
        if (user.IsInRole(AppRoles.SuperAdmin)) return "/Admin";
        if (user.IsInRole(AppRoles.InstitutionUser)) return "/Institution";
        return "/Incidents";
    }

    /// <summary>Admins and institution users use the panel layout; citizens and visitors use the public layout.</summary>
    public static bool UsesPanelLayout(this ClaimsPrincipal user)
        => user.IsInRole(AppRoles.SuperAdmin) || user.IsInRole(AppRoles.InstitutionUser);
}
