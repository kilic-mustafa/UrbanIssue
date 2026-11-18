using System.Globalization;
using Microsoft.Extensions.Localization;

namespace UrbanIssue.Web.Helpers;

/// <summary>All dates are stored as UTC and converted to Europe/Istanbul time only for display.</summary>
public static class DateTimeHelper
{
    private static readonly TimeZoneInfo DisplayZone = ResolveZone();

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { /* try the next id */ }
        }
        return TimeZoneInfo.Utc;
    }

    public static DateTime ToLocal(DateTime utc)
    {
        var value = utc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : utc;
        return TimeZoneInfo.ConvertTimeFromUtc(value.ToUniversalTime(), DisplayZone);
    }

    /// <summary>"15 Kas 2026" or "15 Kas 2026 14:30" in the current culture.</summary>
    public static string Format(DateTime utc, bool withTime = false)
    {
        var local = ToLocal(utc);
        var culture = CultureInfo.CurrentCulture;
        return withTime
            ? local.ToString("d MMM yyyy HH:mm", culture)
            : local.ToString("d MMM yyyy", culture);
    }

    /// <summary>Relative time such as "5 gün önce" / "5 days ago"; older than 30 days falls back to the date.</summary>
    public static string Relative(DateTime utc, IStringLocalizer localizer, DateTime? nowUtc = null)
    {
        var diff = (nowUtc ?? DateTime.UtcNow) - utc.ToUniversalTime();
        if (diff.TotalSeconds < 60) return localizer["Time_JustNow"];
        if (diff.TotalMinutes < 60) return localizer["Time_MinutesAgo", (int)Math.Round(diff.TotalMinutes)];
        if (diff.TotalHours < 24) return localizer["Time_HoursAgo", (int)Math.Round(diff.TotalHours)];
        if (diff.TotalDays < 30) return localizer["Time_DaysAgo", (int)Math.Round(diff.TotalDays)];
        return Format(utc);
    }
}
