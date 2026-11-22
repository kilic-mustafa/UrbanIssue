using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>The rating of a solved incident and the celebration block (PROJECT_PLAN 6.6, 8.3). Incidents added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class FeedbackTests(AppFactory factory) : IAsyncLifetime
{
    private const string MertEmail = "mert@example.com";

    private readonly List<int> _created = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_created.Count == 0) return;
        await factory.WithDbAsync(async db =>
        {
            db.Incidents.RemoveRange(await db.Incidents.Where(i => _created.Contains(i.Id)).ToListAsync());
            await db.SaveChangesAsync();
        });
    }

    // ---------------- helpers ----------------

    private async Task<Incident> AddIncidentAsync(IncidentStatus status, int? rating = null, string? comment = null, string email = AppFactory.CitizenEmail)
        => await factory.WithDbAsync(async db =>
        {
            var owner = await db.Users.SingleAsync(u => u.Email == email);
            var category = await db.Categories.OrderBy(c => c.SortOrder).FirstAsync();
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            var incident = new Incident
            {
                CitizenId = owner.Id, CategoryId = category.Id, CityId = district.CityId, DistrictId = district.Id, Description = "feedback test", Address = "x",
                Latitude = 38.45, Longitude = 27.95, Status = status, SolvedAt = status == IncidentStatus.Solved ? DateTime.UtcNow : null,
                Rating = rating, FeedbackComment = comment, FeedbackAt = rating is null ? null : DateTime.UtcNow
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            _created.Add(incident.Id);
            return incident;
        });

    private async Task<FeedbackOutcome> GiveAsync(Incident incident, int rating, string? comment, string? asUserId = null)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IncidentReportService>().GiveFeedbackAsync(asUserId ?? incident.CitizenId, incident.Id, rating, comment);
    }

    private Task<Incident> ReloadAsync(int id) => factory.WithDbAsync(db => db.Incidents.AsNoTracking().SingleAsync(i => i.Id == id));

    private Task<HttpClient> CitizenAsync(string email = AppFactory.CitizenEmail) => HttpHelpers.SignedInClientAsync(factory, email, AppFactory.DemoPassword);

    private static async Task<string> BodyAsync(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    // ---------------- the service ----------------

    [Fact]
    public async Task The_owner_rates_a_solved_incident_once_with_a_trimmed_comment()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);

        Assert.Equal(FeedbackOutcome.Saved, await GiveAsync(incident, 4, "  Hızlı çözüldü  "));

        var saved = await ReloadAsync(incident.Id);
        Assert.Equal(4, saved.Rating);
        Assert.Equal("Hızlı çözüldü", saved.FeedbackComment);
        Assert.NotNull(saved.FeedbackAt);
    }

    [Fact]
    public async Task A_blank_comment_is_stored_as_nothing()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);

        Assert.Equal(FeedbackOutcome.Saved, await GiveAsync(incident, 5, "   "));

        Assert.Null((await ReloadAsync(incident.Id)).FeedbackComment);
    }

    [Fact]
    public async Task A_second_rating_is_refused_and_the_first_one_stays()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);
        await GiveAsync(incident, 2, "ilk");

        Assert.Equal(FeedbackOutcome.AlreadyGiven, await GiveAsync(incident, 5, "ikinci"));

        var saved = await ReloadAsync(incident.Id);
        Assert.Equal(2, saved.Rating);
        Assert.Equal("ilk", saved.FeedbackComment);
    }

    [Fact]
    public async Task Two_requests_at_the_same_time_save_only_one_rating()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);

        var outcomes = await Task.WhenAll(Enumerable.Range(1, 4).Select(i => GiveAsync(incident, i, $"deneme {i}")));

        Assert.Equal(1, outcomes.Count(o => o == FeedbackOutcome.Saved));
        Assert.Equal(3, outcomes.Count(o => o == FeedbackOutcome.AlreadyGiven));
        Assert.NotNull((await ReloadAsync(incident.Id)).Rating);
    }

    [Theory]
    [InlineData(IncidentStatus.New)]
    [InlineData(IncidentStatus.UnderReview)]
    [InlineData(IncidentStatus.InProgress)]
    [InlineData(IncidentStatus.Rejected)]
    public async Task Only_a_solved_incident_can_be_rated(IncidentStatus status)
    {
        var incident = await AddIncidentAsync(status);

        Assert.Equal(FeedbackOutcome.NotSolved, await GiveAsync(incident, 5, null));

        Assert.Null((await ReloadAsync(incident.Id)).Rating);
    }

    [Fact]
    public async Task Only_the_owner_can_rate_and_a_stranger_gets_not_found()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);
        var mert = await factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Email == MertEmail));

        Assert.Equal(FeedbackOutcome.NotFound, await GiveAsync(incident, 5, null, mert.Id));
        Assert.Equal(FeedbackOutcome.NotFound, await GiveAsync(new Incident { Id = 999_999, CitizenId = incident.CitizenId }, 5, null));
        Assert.Null((await ReloadAsync(incident.Id)).Rating);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public async Task A_rating_outside_one_to_five_is_invalid(int rating)
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);

        Assert.Equal(FeedbackOutcome.Invalid, await GiveAsync(incident, rating, null));

        Assert.Null((await ReloadAsync(incident.Id)).Rating);
    }

    [Fact]
    public async Task The_comment_limit_is_five_hundred_characters()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);

        Assert.Equal(FeedbackOutcome.Invalid, await GiveAsync(incident, 5, new string('a', IncidentReportService.MaxFeedbackCommentLength + 1)));
        Assert.Equal(FeedbackOutcome.Saved, await GiveAsync(incident, 5, new string('a', IncidentReportService.MaxFeedbackCommentLength)));
    }

    // ---------------- the page ----------------

    [Fact]
    public async Task A_solved_incident_without_a_rating_shows_the_celebration_with_the_rating_form()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.Contains("class=\"celebrate", html);
        Assert.Contains("Sorun çözüldü!", html);
        Assert.Contains("id=\"fbForm\"", html);
        Assert.Equal(5, System.Text.RegularExpressions.Regex.Matches(html, "data-star=").Count);
        Assert.Contains("name=\"rating\"", html);
        Assert.Contains("id=\"fbErr\"", html);
    }

    [Fact]
    public async Task A_rated_incident_shows_the_stars_and_the_comment_but_no_form()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved, rating: 4, comment: "Çok memnun kaldım");

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("id=\"fbForm\"", html);
        Assert.Contains("stars readonly", html);
        Assert.Contains("Puan: 4/5", html);
        Assert.Contains("Çok memnun kaldım", html);
        Assert.Contains("teşekkürler", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_open_incident_has_no_celebration_block()
    {
        var incident = await AddIncidentAsync(IncidentStatus.InProgress);

        var html = await BodyAsync(await (await CitizenAsync()).GetAsync($"/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("class=\"celebrate", html);
        Assert.DoesNotContain("fbForm", html);
    }

    [Fact]
    public async Task Posting_the_form_saves_the_rating_and_shows_it_afterwards()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);
        var client = await CitizenAsync();

        var response = await HttpHelpers.PostFormAsync(client, $"/Incidents/Details/{incident.Id}", $"/Incidents/Feedback/{incident.Id}",
            new Dictionary<string, string> { ["rating"] = "5", ["comment"] = "Teşekkürler" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Incidents/Details/{incident.Id}", HttpHelpers.RedirectPath(response));
        var html = await BodyAsync(await client.GetAsync($"/Incidents/Details/{incident.Id}"));
        Assert.Contains("Geri bildiriminiz alındı", html);   // the toast
        Assert.Contains("Puan: 5/5", html);
        Assert.Equal(5, (await ReloadAsync(incident.Id)).Rating);
    }

    [Fact]
    public async Task Posting_without_a_rating_saves_nothing_and_warns()
    {
        var incident = await AddIncidentAsync(IncidentStatus.Solved);
        var client = await CitizenAsync();

        var response = await HttpHelpers.PostFormAsync(client, $"/Incidents/Details/{incident.Id}", $"/Incidents/Feedback/{incident.Id}",
            new Dictionary<string, string> { ["comment"] = "puan yok" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null((await ReloadAsync(incident.Id)).Rating);
        Assert.Contains("1–5 arasında", await BodyAsync(await client.GetAsync($"/Incidents/Details/{incident.Id}")));
    }

    [Fact]
    public async Task Posting_to_someone_elses_incident_is_not_found_and_needs_the_token()
    {
        var elifs = await AddIncidentAsync(IncidentStatus.Solved);
        var own = await AddIncidentAsync(IncidentStatus.Solved, email: MertEmail);
        var mert = await CitizenAsync(MertEmail);

        var response = await HttpHelpers.PostFormAsync(mert, $"/Incidents/Details/{own.Id}", $"/Incidents/Feedback/{elifs.Id}", new Dictionary<string, string> { ["rating"] = "1" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null((await ReloadAsync(elifs.Id)).Rating);

        Assert.Equal(HttpStatusCode.BadRequest, (await mert.PostAsync($"/Incidents/Feedback/{own.Id}", new FormUrlEncodedContent(new Dictionary<string, string> { ["rating"] = "5" }))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().PostAsync($"/Incidents/Feedback/{own.Id}", null)).StatusCode);
    }
}
