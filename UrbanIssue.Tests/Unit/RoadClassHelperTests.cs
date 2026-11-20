using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Unit;

/// <summary>Mapping of the road found by reverse geocoding to a road class (PROJECT_PLAN 6.9).</summary>
public class RoadClassHelperTests
{
    [Theory]
    [InlineData("motorway", null, RoadClass.State)]
    [InlineData("trunk", null, RoadClass.State)]
    [InlineData("primary", null, RoadClass.Main)]
    [InlineData("secondary", null, RoadClass.Main)]
    [InlineData("tertiary", null, RoadClass.Main)]
    [InlineData("residential", null, RoadClass.Local)]
    [InlineData("unclassified", null, RoadClass.Local)]
    [InlineData("living_street", null, RoadClass.Local)]
    [InlineData("service", null, RoadClass.Local)]
    [InlineData("pedestrian", null, RoadClass.Local)]
    public void The_osm_road_type_decides_the_class(string type, string? reference, RoadClass expected)
        => Assert.Equal(expected, RoadClassHelper.FromOsm(type, reference));

    [Theory]
    [InlineData("primary", "D550")]
    [InlineData("primary", "D-300")]
    [InlineData("secondary", "D 100")]
    [InlineData("tertiary", "O-5")]
    [InlineData("residential", "d550")]
    [InlineData("primary", "E87;D550")]
    public void A_state_road_number_wins_over_the_road_type(string type, string reference)
        => Assert.Equal(RoadClass.State, RoadClassHelper.FromOsm(type, reference));

    [Theory]
    [InlineData("primary", "35-12")]
    [InlineData("residential", "DX")]
    [InlineData("residential", "")]
    public void Other_references_do_not_change_the_class(string type, string reference)
        => Assert.Equal(RoadClassHelper.FromOsm(type, null), RoadClassHelper.FromOsm(type, reference));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("footway", null)]
    [InlineData("track", "")]
    [InlineData("path", "35-12")]
    public void An_unknown_road_gives_no_class(string? type, string? reference)
        => Assert.Null(RoadClassHelper.FromOsm(type, reference));

    [Fact]
    public void The_type_is_compared_ignoring_case_and_spaces()
        => Assert.Equal(RoadClass.Main, RoadClassHelper.FromOsm("  PRIMARY ", null));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("State", RoadClass.State)]
    [InlineData("main", RoadClass.Main)]
    [InlineData("Local", RoadClass.Local)]
    public void The_hidden_form_value_is_read_as_an_enum_name(string? value, RoadClass? expected)
    {
        Assert.True(RoadClassHelper.TryParse(value, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData("Highway")]
    [InlineData("7")]
    [InlineData("-1")]
    public void Anything_else_in_the_hidden_form_value_is_refused(string value)
        => Assert.False(RoadClassHelper.TryParse(value, out _));
}
