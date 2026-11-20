namespace UrbanIssue.Web.Helpers;

/// <summary>Distances on the map. No PostGIS: a bounding box narrows the query, Haversine gives the exact distance in memory.</summary>
public static class GeoHelper
{
    private const double EarthRadiusMeters = 6_371_000;
    private const double MetersPerDegreeOfLatitude = 111_320;

    public static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = ToRadians(lat2 - lat1);
        var dLng = ToRadians(lng2 - lng1);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>A box that surely contains every point within <paramref name="radiusMeters"/> of the given point.</summary>
    public static (double MinLat, double MaxLat, double MinLng, double MaxLng) BoundingBox(double lat, double lng, double radiusMeters)
    {
        var dLat = radiusMeters / MetersPerDegreeOfLatitude;
        var dLng = radiusMeters / (MetersPerDegreeOfLatitude * Math.Max(0.01, Math.Cos(ToRadians(lat))));
        return (lat - dLat, lat + dLat, lng - dLng, lng + dLng);
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
