using Microsoft.Extensions.Localization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class AiTriageTests(AppFactory factory)
{
    /// <summary>Answers every call with the given text; a null text is a service that is down.</summary>
    private sealed class FakeGemini(Func<string?> answer) : HttpMessageHandler, IHttpClientFactory
    {
        public List<string> Sent { get; } = [];

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            if (answer() is not { } text) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            var body = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new[] { new { text } } } } } });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static readonly IConfiguration WithKey =
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:ApiKey"] = "test" }).Build();

    [Theory]
    [InlineData("Sokakta gaz kokusu var", IncidentPriority.Urgent)]
    [InlineData("Rögar kapağı kırık, tehlike yaratıyor", IncidentPriority.High)]
    [InlineData("Parktaki bank boyanmalı", IncidentPriority.Normal)]
    [InlineData("Trafik lambası sürekli kırmızı yanıyor", IncidentPriority.Normal)]
    public void Without_the_ai_words_decide_the_priority(string text, IncidentPriority expected)
        => Assert.Equal(expected, IncidentTriage.RulePriority(text));

    [Fact]
    public async Task The_ai_answer_is_stored_but_never_over_a_staff_choice()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>();
        var report = await NewReport(db, new string('a', 200), 39.10, 28.10, coordinator: true);
        try
        {
            var institution = await db.Institutions.Where(i => i.IsActive).Select(i => i.Id).FirstAsync();
            var fake = new FakeGemini(() => $"{{\"priority\":\"urgent\",\"summary\":\"short\",\"institutionId\":{institution}}}");
            var triage = new IncidentTriage(db, fake, WithKey);

            await triage.ProcessAsync(report.Id, CancellationToken.None);
            var stored = await db.Incidents.AsNoTracking().SingleAsync(i => i.Id == report.Id);
            Assert.Equal((IncidentPriority.Urgent, "short", institution), (stored.Priority, stored.Summary, stored.SuggestedInstitutionId));

            Assert.False(await triage.SetByStaffAsync(report.Id, IncidentPriority.Low, institutionId: -1, CancellationToken.None));
            Assert.True(await triage.SetByStaffAsync(report.Id, IncidentPriority.Low, null, CancellationToken.None));
            await triage.ProcessAsync(report.Id, CancellationToken.None);
            Assert.Equal(IncidentPriority.Low, (await db.Incidents.AsNoTracking().SingleAsync(i => i.Id == report.Id)).Priority);
        }
        finally
        {
            await db.Incidents.Where(i => i.Id == report.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task The_ai_is_asked_about_duplicates_first_and_the_category_rule_is_the_fallback()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>();
        var reports = scope.ServiceProvider.GetRequiredService<IncidentReportService>();
        // a place of its own, far from the sample data
        var report = await NewReport(db, "broken bench", 39.20, 28.20);
        try
        {
            var otherCategory = await db.Categories.Where(c => c.Id != report.CategoryId).Select(c => c.Id).FirstAsync();
            string? answer = $"{{\"ids\":[{report.Id}]}}";
            var finder = new DuplicateFinder(reports, new FakeGemini(() => answer), WithKey);
            Task<List<NearbyIncident>> Find(int category) => finder.FindAsync(39.20, 28.20, category, "someone-else", "the bench is broken", CancellationToken.None);

            Assert.Equal(report.Id, Assert.Single(await Find(otherCategory)).Id); // the AI sees past a wrong category
            answer = "{\"ids\":[]}";
            Assert.Empty(await Find(report.CategoryId));
            answer = null; // the service is down
            Assert.Equal(report.Id, Assert.Single(await Find(report.CategoryId)).Id);
            Assert.Empty(await Find(otherCategory));
        }
        finally
        {
            await db.Incidents.Where(i => i.Id == report.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task The_assistant_asks_the_ai_only_when_it_has_no_ready_answer()
    {
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var calls = 0;
        var chat = new AssistantChat(services.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>(), services.GetRequiredService<UrbanAssistant>(),
            new FakeGemini(() => { calls++; return "from the ai"; }), WithKey,
            services.GetRequiredService<IStringLocalizer<UrbanIssue.Web.SharedResource>>(), TimeProvider.System);

        foreach (var question in new[] { "Merhaba", "şifremi unuttum", "nasıl kayıt olurum?" })
            Assert.NotEqual("from the ai", (await chat.Guest(question, CancellationToken.None)).Text);
        Assert.Equal(0, calls);

        // a described problem and an open question still go to the AI
        foreach (var question in new[] { "Sokak lambası yanmıyor, şifre gibi bir kutu açık", "Öncelik nedir?" })
            Assert.Equal("from the ai", (await chat.Guest(question, CancellationToken.None)).Text);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Staff_change_the_priority_and_citizens_never_see_it()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>();
        var report = await NewReport(db, "priority page check", 39.30, 28.30);
        try
        {
            using var admin = await HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);
            var url = $"/Admin/Incidents/Details/{report.Id}";
            await HttpHelpers.PostFormAsync(admin, url, $"/Admin/Incidents/SetPriority/{report.Id}", new() { ["priority"] = "Urgent" });

            Assert.Equal(IncidentPriority.Urgent, (await db.Incidents.AsNoTracking().SingleAsync(i => i.Id == report.Id)).Priority);
            var panel = WebUtility.HtmlDecode(await admin.GetStringAsync(url));
            // the other levels ask before they save; the selected one does not submit
            Assert.Contains("data-confirm=\"Öncelik “{button}” olarak değiştirilsin mi?\"", panel);
            Assert.Contains("type=\"button\" name=\"priority\" value=\"Urgent\"", panel);
            Assert.Contains("type=\"submit\" name=\"priority\" value=\"Low\"", panel);
            using var visitor = factory.CreateClient();
            var page = WebUtility.HtmlDecode(await visitor.GetStringAsync($"/Explore/Details/{report.Id}"));
            Assert.DoesNotContain("Öncelik", page);
        }
        finally
        {
            await db.Incidents.Where(i => i.Id == report.Id).ExecuteDeleteAsync();
        }
    }

    [Theory]
    [InlineData("tr")]
    [InlineData("en")]
    public async Task The_wizard_question_finds_the_report_in_both_languages(string language)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UrbanIssue.Web.Data.AppDbContext>();
        var report = await NewReport(db, "lamp is out " + language, 39.40, 28.40);
        try
        {
            using var citizen = factory.CreateClient();
            citizen.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
            var email = $"dup-{language}-{Guid.NewGuid():N}@example.com";
            await HttpHelpers.PostFormAsync(citizen, "/Account/Register", "/Account/Register", new()
            {
                ["FullName"] = "Duplicate Check", ["Email"] = email, ["Password"] = "Test-pass1", ["ConfirmPassword"] = "Test-pass1", ["AcceptKvkk"] = "true"
            });
            var response = await HttpHelpers.PostFormAsync(citizen, "/Incidents/Create",
                $"/Lookup/Duplicates?lat=39.4&lng=28.4&categoryId={report.CategoryId}", new() { ["description"] = "the lamp does not work" });

            Assert.Contains($"\"id\":{report.Id},", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            await db.Incidents.Where(i => i.Id == report.Id).ExecuteDeleteAsync();
        }
    }

    private static async Task<Incident> NewReport(UrbanIssue.Web.Data.AppDbContext db, string description, double lat, double lng, bool coordinator = false)
    {
        var model = await db.Incidents.AsNoTracking().FirstAsync();
        var report = new Incident
        {
            CitizenId = model.CitizenId, CategoryId = model.CategoryId, CityId = model.CityId, DistrictId = model.DistrictId,
            Description = description, Address = "x", Latitude = lat, Longitude = lng, IsPublic = true,
            RoutedVia = coordinator ? RoutingSource.CategoryDefault : null
        };
        db.Incidents.Add(report);
        await db.SaveChangesAsync();
        return report;
    }
}
