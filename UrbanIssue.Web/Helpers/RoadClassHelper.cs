using System.Text.RegularExpressions;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Helpers;

/// <summary>
/// Turns the road found by reverse geocoding into a <see cref="RoadClass"/> (PROJECT_PLAN 6.9). This is the only place of that mapping.
/// The citizen never sees or chooses the result; it only decides which routing rule applies.
/// </summary>
public static partial class RoadClassHelper
{
    /// <summary>OSM road reference numbers of Turkish state roads: "D550", "D-550", "D 100", "O-5".</summary>
    [GeneratedRegex(@"^\s*[DO][\s-]?\d", RegexOptions.IgnoreCase)]
    private static partial Regex StateRoadReference();

    /// <param name="highwayType">The OSM <c>highway</c> value of the nearest road, e.g. "residential" (<c>type</c> of the Nominatim answer).</param>
    /// <param name="reference">The OSM <c>ref</c> of the road, e.g. "D550", or null.</param>
    /// <returns>The road class, or null when it cannot be told (only the general routing rules apply then).</returns>
    public static RoadClass? FromOsm(string? highwayType, string? reference)
    {
        var type = highwayType?.Trim().ToLowerInvariant();

        // a state road number wins over the road type: a "primary" road with ref D300 is a state road
        if (type is "motorway" or "trunk" || IsStateRoadReference(reference)) return RoadClass.State;

        return type switch
        {
            "primary" or "secondary" or "tertiary" => RoadClass.Main,
            "residential" or "unclassified" or "living_street" or "service" or "pedestrian" => RoadClass.Local,
            _ => null
        };
    }

    // an OSM ref can list several roads ("D550;D300")
    private static bool IsStateRoadReference(string? reference)
        => !string.IsNullOrWhiteSpace(reference) && reference.Split(';').Any(part => StateRoadReference().IsMatch(part));

    /// <summary>Parses the hidden form value. Empty means "unknown"; anything else must be an enum name.</summary>
    public static bool TryParse(string? value, out RoadClass? roadClass)
    {
        roadClass = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (Enum.TryParse<RoadClass>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            roadClass = parsed;
            return true;
        }
        return false;
    }
}
