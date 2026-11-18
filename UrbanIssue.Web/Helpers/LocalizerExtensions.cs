using Microsoft.Extensions.Localization;

namespace UrbanIssue.Web.Helpers;

public static class LocalizerExtensions
{
    /// <summary>
    /// Replaces named placeholders such as {name} or {id} with the properties of <paramref name="args"/>
    /// (for example <c>L.Named("Auth_Welcome", new { name = "Elif" })</c>). The values are not encoded here.
    /// </summary>
    public static string Named(this IStringLocalizer localizer, string key, IReadOnlyDictionary<string, string> values)
    {
        var text = localizer[key].Value;
        foreach (var (name, value) in values) text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        return text;
    }

    public static string Named(this IStringLocalizer localizer, string key, object args)
    {
        var text = localizer[key].Value;
        foreach (var property in args.GetType().GetProperties())
        {
            var value = Convert.ToString(property.GetValue(args), System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
            text = text.Replace("{" + property.Name + "}", value, StringComparison.Ordinal);
        }
        return text;
    }
}
