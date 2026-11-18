using System.Globalization;
using System.Security.Claims;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Unit;

public class HelperTests
{
    [Fact]
    public void ToLocal_converts_utc_to_istanbul_time()
    {
        var utc = new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 11, 18, 13, 0, 0), DateTimeHelper.ToLocal(utc));
    }

    [Fact]
    public void Format_uses_the_current_culture_and_local_time()
    {
        var utc = new DateTime(2026, 11, 18, 21, 30, 0, DateTimeKind.Utc); // 00:30 next day in Istanbul
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal("19 Kas 2026 00:30", DateTimeHelper.Format(utc, withTime: true));
            Assert.Equal("19 Kas 2026", DateTimeHelper.Format(utc));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(30, "Time_JustNow")]
    [InlineData(5 * 60, "Time_MinutesAgo")]
    [InlineData(3 * 3600, "Time_HoursAgo")]
    [InlineData(5 * 86400, "Time_DaysAgo")]
    public void Relative_picks_the_right_unit(int secondsAgo, string expectedKey)
    {
        var now = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
        var text = DateTimeHelper.Relative(now.AddSeconds(-secondsAgo), new FakeLocalizer(), now);
        Assert.StartsWith(expectedKey, text);
    }

    [Theory]
    [InlineData("tr", "tr")]
    [InlineData("tr-TR", "tr")]
    [InlineData("en-US", "en")]
    [InlineData("EN", "en")]
    [InlineData("de", "tr")]
    [InlineData(null, "tr")]
    public void NormalizeLanguage_only_returns_supported_languages(string? input, string expected)
        => Assert.Equal(expected, CultureHelper.NormalizeLanguage(input));

    [Theory]
    [InlineData("Ahmet Yılmaz", "Ahmet Y.")]
    [InlineData("Ayşe Nur Koç", "Ayşe K.")]
    [InlineData("Elif", "Elif")]
    [InlineData("", "")]
    public void ShortName_hides_the_surname(string fullName, string expected)
        => Assert.Equal(expected, StatusHelper.ShortName(fullName));

    [Theory]
    [InlineData("Manisa Büyükşehir Belediyesi", "MB")]
    [InlineData("MASKİ", "M")]
    [InlineData(null, "?")]
    public void Initials_uses_the_first_letters(string? name, string expected)
        => Assert.Equal(expected, StatusHelper.Initials(name));

    [Theory]
    [InlineData(IncidentStatus.New, "blue", "bi-stars", true)]
    [InlineData(IncidentStatus.UnderReview, "violet", "bi-eye", true)]
    [InlineData(IncidentStatus.InProgress, "sun", "bi-hourglass-split", true)]
    [InlineData(IncidentStatus.Solved, "mint", "bi-check2-circle", false)]
    [InlineData(IncidentStatus.Rejected, "coral", "bi-x-circle", false)]
    public void Status_presentation_matches_the_plan(IncidentStatus status, string tone, string icon, bool open)
    {
        Assert.Equal(tone, StatusHelper.Tone(status));
        Assert.Equal(icon, StatusHelper.Icon(status));
        Assert.Equal(open, StatusHelper.IsOpen(status));
        Assert.Equal("Status_" + status, StatusHelper.ResourceKey(status));
    }

    [Fact]
    public void Claims_helpers_read_the_institution_from_the_claim()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Role, AppRoles.InstitutionUser),
            new Claim(AppClaimTypes.InstitutionId, "7")
        ], "test");
        var user = new ClaimsPrincipal(identity);

        Assert.Equal("user-1", user.GetUserId());
        Assert.Equal(7, user.GetInstitutionId());
        Assert.Equal("/Institution", user.GetHomePath());
        Assert.True(user.UsesPanelLayout());
    }

    [Fact]
    public void Claims_helpers_return_null_without_an_institution_claim()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, AppRoles.Citizen)], "test"));
        Assert.Null(user.GetInstitutionId());
        Assert.Equal("/Incidents", user.GetHomePath());
        Assert.False(user.UsesPanelLayout());
    }

    [Fact]
    public void Named_replaces_placeholders()
    {
        var localizer = new NamedLocalizer("Hello {name}, you have {n} items");
        Assert.Equal("Hello Elif, you have 3 items", localizer.Named("x", new { name = "Elif", n = 3 }));
    }

    private class NamedLocalizer(string text) : Microsoft.Extensions.Localization.IStringLocalizer
    {
        public Microsoft.Extensions.Localization.LocalizedString this[string name] => new(name, text);
        public Microsoft.Extensions.Localization.LocalizedString this[string name, params object[] arguments] => new(name, text);
        public IEnumerable<Microsoft.Extensions.Localization.LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
