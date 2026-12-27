using System.Globalization;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Helpers;

/// <summary>Text and date filters of the request lists and maps, shared by the institution and admin panels.</summary>
public static class IncidentSearch
{
    public const int MaxLength = 100;

    public static string? Normalize(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        return value.Length > MaxLength ? value[..MaxLength] : value;
    }

    /// <summary>A number (with or without "#") finds that request; other text is looked for in the address and the description.</summary>
    public static IQueryable<Incident> Matching(this IQueryable<Incident> query, string? text)
    {
        if (Normalize(text) is not { } value) return query;
        if (int.TryParse(value.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            return query.Where(i => i.Id == id);
        var term = value.ToLowerInvariant();
        return query.Where(i => i.Address.ToLower().Contains(term) || i.Description.ToLower().Contains(term));
    }

    public static DateOnly? ParseDate(string? value)
        => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
           && date.Year is > 1900 and < 9999 ? date : null;

    /// <summary>The date as the filter fields expect it, or null when it was not a date.</summary>
    public static string? Field(string? value) => ParseDate(value)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Requests created on the local days from..to (both included).</summary>
    public static IQueryable<Incident> CreatedBetween(this IQueryable<Incident> query, string? from, string? to)
    {
        if (ParseDate(from) is DateOnly first)
        {
            var start = LocalDayStartUtc(first);
            query = query.Where(i => i.CreatedAt >= start);
        }
        if (ParseDate(to) is DateOnly last)
        {
            var end = LocalDayStartUtc(last.AddDays(1));
            query = query.Where(i => i.CreatedAt < end);
        }
        return query;
    }

    private static DateTime LocalDayStartUtc(DateOnly day)
    {
        var guess = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        return guess - (DateTimeHelper.ToLocal(guess) - guess);
    }
}
