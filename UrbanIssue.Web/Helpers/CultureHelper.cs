using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace UrbanIssue.Web.Helpers;

public static class CultureHelper
{
    public const string DefaultLanguage = "tr";

    public static readonly CultureInfo[] SupportedCultures = [new("tr-TR"), new("en-US")];

    /// <summary>"tr" or "en" for any culture name; unknown values fall back to Turkish.</summary>
    public static string NormalizeLanguage(string? language)
        => string.Equals(language?.Split('-')[0], "en", StringComparison.OrdinalIgnoreCase) ? "en" : DefaultLanguage;

    public static string ToCultureName(string? language) => NormalizeLanguage(language) == "en" ? "en-US" : "tr-TR";

    public static string CurrentLanguage => NormalizeLanguage(CultureInfo.CurrentUICulture.Name);

    public static bool IsEnglish => CurrentLanguage == "en";

    /// <summary>Writes the culture cookie (one year).</summary>
    public static void SetCultureCookie(HttpResponse response, string? language)
    {
        var value = CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(ToCultureName(language)));
        response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName, value, new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            HttpOnly = false
        });
    }
}
