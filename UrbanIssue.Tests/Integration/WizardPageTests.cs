using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>The report wizard page, its post, and the "sent" screens (PROJECT_PLAN 8.3, 6.5, 6.9). Incidents added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class WizardPageTests(AppFactory factory) : IAsyncLifetime
{
    private const double InsideLat = 38.45, InsideLng = 27.95; // Yunusemre, no seeded incident nearby
    private const string MertEmail = "mert@example.com";
    private const int Roads = 3, Noise = 10;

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

    private Task<HttpClient> CitizenAsync(string email = AppFactory.CitizenEmail) => HttpHelpers.SignedInClientAsync(factory, email, AppFactory.DemoPassword);

    private Task<int> CategoryIdAsync(int sortOrder) => factory.WithDbAsync(db => db.Categories.Where(c => c.SortOrder == sortOrder).Select(c => c.Id).SingleAsync());

    private async Task<HttpResponseMessage> PostWizardAsync(HttpClient client, Action<Dictionary<string, string>>? change = null, bool withPhoto = true)
    {
        var district = await factory.WithDbAsync(db => db.Districts.SingleAsync(d => d.Name == "Yunusemre"));
        var fields = new Dictionary<string, string>
        {
            ["Description"] = "Yolda büyük bir çukur var.",
            ["IsPublic"] = "true",
            ["Latitude"] = InsideLat.ToString("F6", CultureInfo.InvariantCulture),
            ["Longitude"] = InsideLng.ToString("F6", CultureInfo.InvariantCulture),
            ["Address"] = "Test Cd. No: 1, Yunusemre / Manisa",
            ["CityId"] = district.CityId.ToString(),
            ["DistrictId"] = district.Id.ToString(),
            ["CategoryId"] = (await CategoryIdAsync(Roads)).ToString(),
            ["RoadClass"] = "Local"
        };
        change?.Invoke(fields);

        var page = await client.GetAsync("/Incidents/Create");
        var token = HttpHelpers.ExtractToken(await page.Content.ReadAsStringAsync());
        var content = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        foreach (var (key, value) in fields) content.Add(new StringContent(value), key);
        if (withPhoto)
        {
            var photo = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1, 1, 2]);
            photo.Headers.ContentType = new("image/jpeg");
            content.Add(photo, "Photos", "photo.jpg");
        }
        return await client.PostAsync("/Incidents/Create", content);
    }

    private async Task<int> RememberCreatedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var match = Regex.Match(HttpHelpers.RedirectPath(response)!, @"^/Incidents/Created/(\d+)$");
        Assert.True(match.Success, HttpHelpers.RedirectPath(response));
        var id = int.Parse(match.Groups[1].Value);
        _created.Add(id);
        return id;
    }

    private Task<int> IncidentCountAsync() => factory.WithDbAsync(db => db.Incidents.CountAsync());

    // ---------------- the page ----------------

    [Fact]
    public async Task The_wizard_page_has_five_steps_the_map_settings_and_the_texts_for_the_script()
    {
        var html = await (await (await CitizenAsync()).GetAsync("/Incidents/Create")).Content.ReadAsStringAsync();

        foreach (var step in new[] { 1, 2, 3, 4, 5 }) Assert.Contains($"data-step=\"{step}\"", html);
        Assert.Contains("enctype=\"multipart/form-data\"", html);
        Assert.Contains("id=\"wizard-config\"", html);
        Assert.Contains("\"minLat\"", html);
        Assert.Contains("/js/incident-wizard.js", html);
        Assert.Contains("data-cat=", html);
        Assert.Contains("Yunusemre", html);          // districts for the form
        Assert.DoesNotContain("Karayolları", html);  // the road class and its institutions are never part of the page
    }

    [Fact]
    public async Task Every_text_the_wizard_script_needs_is_translated_and_none_is_a_raw_key()
    {
        var html = await (await (await CitizenAsync()).GetAsync("/Incidents/Create")).Content.ReadAsStringAsync();
        var json = Regex.Match(html, "<script type=\"application/json\" id=\"wizard-config\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        using var config = System.Text.Json.JsonDocument.Parse(WebUtility.HtmlDecode(json));
        var texts = config.RootElement.GetProperty("texts").EnumerateObject().ToList();

        Assert.NotEmpty(texts);
        // a missing resx key makes the localizer return the key itself
        Assert.All(texts, t => Assert.DoesNotMatch(@"^[A-Z][A-Za-z]+(_[A-Za-z]+)+$", t.Value.GetString()!));
        // the duplicate hint needs the label of an already supported incident
        Assert.Contains(texts, t => t.Name == "supportedButton");
    }

    [Fact]
    public async Task Only_citizens_can_open_the_wizard()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().GetAsync("/Incidents/Create")).StatusCode);

        var institution = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        var response = await institution.GetAsync("/Incidents/Create");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
    }

    // ---------------- the post ----------------

    [Fact]
    public async Task A_valid_post_creates_the_report_and_opens_the_sent_screen_with_the_institution()
    {
        var client = await CitizenAsync();
        var id = await RememberCreatedAsync(await PostWizardAsync(client));

        var incident = await factory.WithDbAsync(db => db.Incidents.Include(i => i.Photos).Include(i => i.Citizen).SingleAsync(i => i.Id == id));
        Assert.Single(incident.Photos);
        Assert.Equal(AppFactory.CitizenEmail, incident.Citizen.Email);

        var sent = await client.GetAsync($"/Incidents/Created/{id}");
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var html = await sent.Content.ReadAsStringAsync();
        Assert.Contains($"#{id}", html);
        Assert.Contains("Yunusemre Belediyesi", html);
    }

    [Fact]
    public async Task A_report_without_a_rule_says_that_it_waits_for_assignment()
    {
        var client = await CitizenAsync();
        var noise = (await CategoryIdAsync(Noise)).ToString();
        var id = await RememberCreatedAsync(await PostWizardAsync(client, f => { f["CategoryId"] = noise; f["RoadClass"] = ""; }));

        var incident = await factory.WithDbAsync(db => db.Incidents.SingleAsync(i => i.Id == id));
        Assert.Null(incident.InstitutionId);

        var html = await (await client.GetAsync($"/Incidents/Created/{id}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Yunusemre Belediyesi", html);
        Assert.Contains("hourglass-split", html);
    }

    [Fact]
    public async Task A_report_without_a_photo_shows_the_wizard_again_with_a_message_and_creates_nothing()
    {
        var client = await CitizenAsync();
        var before = await IncidentCountAsync();

        var response = await PostWizardAsync(client, withPhoto: false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"wServerError\"", html);
        Assert.Contains("yeniden eklemeniz", html);          // the files cannot be sent back: the page says so
        Assert.Contains("Yolda büyük bir çukur var.", html); // the text the citizen typed is kept
        Assert.Equal(before, await IncidentCountAsync());
    }

    [Fact]
    public async Task A_report_without_a_description_is_sent_back_and_creates_nothing()
    {
        var client = await CitizenAsync();
        var before = await IncidentCountAsync();

        var response = await PostWizardAsync(client, f => f["Description"] = "   ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"wServerError\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(before, await IncidentCountAsync());
    }

    [Fact]
    public async Task A_location_outside_the_service_area_blocks_the_report()
    {
        var client = await CitizenAsync();
        var before = await IncidentCountAsync();

        var response = await PostWizardAsync(client, f => { f["Latitude"] = "41.015000"; f["Longitude"] = "28.979000"; }); // Istanbul

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"wServerError\"", html);
        Assert.Contains("Manisa", html);
        Assert.Equal(before, await IncidentCountAsync());
    }

    [Fact]
    public async Task Coordinates_that_are_not_numbers_are_rejected()
    {
        var client = await CitizenAsync();
        var before = await IncidentCountAsync();

        var response = await PostWizardAsync(client, f => f["Latitude"] = "abc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"wServerError\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(before, await IncidentCountAsync());
    }

    [Fact]
    public async Task The_post_needs_the_anti_forgery_token()
    {
        var client = await CitizenAsync();
        var response = await client.PostAsync("/Incidents/Create", new MultipartFormDataContent { { new StringContent("x"), "Description" } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------------- the sent screens ----------------

    [Fact]
    public async Task The_sent_screen_belongs_to_the_owner_only()
    {
        var elif = await CitizenAsync();
        var id = await RememberCreatedAsync(await PostWizardAsync(elif));

        Assert.Equal(HttpStatusCode.NotFound, (await (await CitizenAsync(MertEmail)).GetAsync($"/Incidents/Created/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elif.GetAsync("/Incidents/Created/999999")).StatusCode);
    }

    [Fact]
    public async Task The_support_saved_screen_is_only_for_a_supporter_of_a_public_incident()
    {
        var incidentId = await factory.WithDbAsync(db => db.Incidents
            .Where(i => i.IsPublic && i.Citizen.Email == AppFactory.CitizenEmail && i.Status == IncidentStatus.New && !i.Supports.Any(s => s.User.Email == MertEmail))
            .OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());
        var mert = await CitizenAsync(MertEmail);

        Assert.Equal(HttpStatusCode.NotFound, (await mert.GetAsync($"/Incidents/Supported/{incidentId}")).StatusCode); // has not supported yet

        Assert.Equal(HttpStatusCode.OK, (await HttpHelpers.PostJsonAsync(mert, "/Profile", $"/Explore/Support/{incidentId}")).StatusCode);
        try
        {
            var page = await mert.GetAsync($"/Incidents/Supported/{incidentId}");
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Contains($"#{incidentId}", await page.Content.ReadAsStringAsync());
        }
        finally
        {
            await HttpHelpers.PostJsonAsync(mert, "/Profile", $"/Explore/Support/{incidentId}"); // support again = take it back
        }
    }

    [Fact]
    public async Task The_first_step_offers_a_take_photo_button_that_opens_the_camera_next_to_the_gallery_picker()
    {
        using var client = await CitizenAsync();

        var html = await (await client.GetAsync("/Incidents/Create")).Content.ReadAsStringAsync();

        var step = html[html.IndexOf("data-step=\"1\"", StringComparison.Ordinal)..html.IndexOf("data-step=\"2\"", StringComparison.Ordinal)];
        Assert.Contains("Fotoğraf ekle", step);                        // the gallery picker stays
        Assert.Contains("for=\"wCamera\"", step);                      // the new button
        Assert.Contains("Fotoğraf çek", step);
        Assert.Contains("id=\"wCamera\"", step);
        Assert.Contains("capture=\"environment\"", step);              // opens the rear camera on phones
        Assert.Contains("accept=\"image/*\"", step[step.IndexOf("id=\"wCamera\"", StringComparison.Ordinal)..]);   // generic, so iOS opens the camera
        Assert.Contains("btn-camera", step);
        Assert.Contains("cameraCapture", html);                       // texts of the live camera view used on computers
        Assert.Contains("cameraError", html);
        Assert.Contains("<i class=\"bi bi-compass\"", html);        // the navbar links carry icons
    }
}
