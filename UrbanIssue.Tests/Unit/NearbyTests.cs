using System.Globalization;
using UrbanIssue.Web.Controllers;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Unit;

public class NearbyTests
{
    [Fact]
    public void Rejects_missing_out_of_range_or_imprecise_locations()
    {
        Assert.True(NearbyController.Valid(new(38.61, 27.42, 10)));
        Assert.True(NearbyController.Valid(new(38.61, 27.42, 400)));
        Assert.False(NearbyController.Valid(new(null, 27, 10)));
        Assert.False(NearbyController.Valid(new(91, 27, 10)));
        Assert.False(NearbyController.Valid(new(38, 181, 10)));
        Assert.False(NearbyController.Valid(new(38, 27, 501)));
        Assert.False(NearbyController.Valid(new(38, 27, double.NaN)));
    }

    [Fact]
    public void Open_reports_inside_the_circle_are_eligible_and_private_ones_only_for_their_author()
    {
        Incident Sample(int id) => new() { Id = id, Latitude = 38.61, Longitude = 27.42, CitizenId = "other" };
        var items = Enumerable.Range(1, 9).Select(Sample).ToArray();
        items[0].Latitude += .00449;
        items[1].Latitude += .00451;
        items[2].CitizenId = "me";
        items[3].IsPublic = false;
        items[4].Status = IncidentStatus.Rejected;
        items[5].Status = IncidentStatus.Solved;
        items[6].Status = IncidentStatus.InProgress;
        items[7].Status = IncidentStatus.UnderReview;
        items[8].Latitude += .004;
        items[8].Longitude += .004;
        var eligible = NearbyController.Candidates(items.AsQueryable(), "me", 38.61, 27.42)
            .AsEnumerable().Where(i => GeoHelper.DistanceMeters(38.61, 27.42, i.Latitude, i.Longitude) <= NearbyController.Radius);
        Assert.Equal(new[] { 1, 3, 7, 8 }, eligible.Select(i => i.Id)); // 3 is my own, 4 is private and someone else's
    }

    [Fact]
    public void Every_example_has_a_distinct_key_and_both_languages()
    {
        Assert.Equal(6, DemoAnnouncements.Examples.Select(e => e.Key).Distinct().Count());
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var e in DemoAnnouncements.Examples)
            {
                var n = new Announcement { Title = e.Title, Body = e.Body, TitleEn = e.TitleEn, BodyEn = e.BodyEn };
                CultureInfo.CurrentUICulture = new CultureInfo("en-US");
                Assert.Equal(e.TitleEn, n.DisplayTitle);
                Assert.Equal(e.BodyEn, n.DisplayBody);
                CultureInfo.CurrentUICulture = new CultureInfo("tr-TR");
                Assert.Equal(e.Title, n.DisplayTitle);
                Assert.Equal(e.Body, n.DisplayBody);
            }
        }
        finally { CultureInfo.CurrentUICulture = culture; }
    }
}
