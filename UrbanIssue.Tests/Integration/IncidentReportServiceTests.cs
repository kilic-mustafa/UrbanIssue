using Microsoft.AspNetCore.Http;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>Creating incidents, support and the duplicate hint (PROJECT_PLAN 6.5, 6.5.1, 6.8, 6.9). Incidents added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public class IncidentReportServiceTests(AppFactory factory) : IAsyncLifetime
{
    // a spot in the city that has no seeded incident nearby
    private const double BaseLat = 38.45, BaseLng = 27.95;
    private const double MetersPerDegree = 111_195;
    private const int Roads = 3, Pavement = 4, AbandonedVehicle = 9, Noise = 10;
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

    private Task<string> UserIdAsync(string email) => factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
    private Task<int> CategoryIdAsync(int sortOrder) => factory.WithDbAsync(db => db.Categories.Where(c => c.SortOrder == sortOrder).Select(c => c.Id).SingleAsync());

    private async Task<(int City, int District)> PlaceAsync()
        => await factory.WithDbAsync(async db =>
        {
            var district = await db.Districts.SingleAsync(d => d.Name == "Yunusemre");
            return (district.CityId, district.Id);
        });

    private async Task<NewIncident> RequestAsync(int categorySortOrder = Roads, Action<List<IFormFile>>? photos = null, double lat = BaseLat, double lng = BaseLng,
        string description = "Yolda büyük bir çukur var.", string address = "Test Cd. No: 1, Yunusemre / Manisa", RoadClass? road = RoadClass.Local, int? categoryId = null, int? districtId = null)
    {
        var place = await PlaceAsync();
        var files = new List<IFormFile> { TestFiles.Jpeg() };
        photos?.Invoke(files);
        return new NewIncident(categoryId ?? await CategoryIdAsync(categorySortOrder), description, true, lat, lng, address, place.City, districtId ?? place.District, road, files);
    }

    private async Task<CreateIncidentResult> CreateAsync(NewIncident request, string email = AppFactory.CitizenEmail)
    {
        var userId = await UserIdAsync(email);
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IncidentReportService>().CreateAsync(userId, request);
        if (result.Incident is not null) _created.Add(result.Incident.Id);
        return result;
    }

    private async Task<int> IncidentCountAsync() => await factory.WithDbAsync(db => db.Incidents.CountAsync());

    private async Task<int> AddIncidentAsync(string ownerEmail, int categorySortOrder, double metersNorth, IncidentStatus status = IncidentStatus.New, bool isPublic = true)
    {
        var owner = await UserIdAsync(ownerEmail);
        var category = await CategoryIdAsync(categorySortOrder);
        var place = await PlaceAsync();
        return await factory.WithDbAsync(async db =>
        {
            var incident = new Incident
            {
                CitizenId = owner, CategoryId = category, CityId = place.City, DistrictId = place.District,
                Description = "nearby test", Address = "x", Latitude = BaseLat + metersNorth / MetersPerDegree, Longitude = BaseLng,
                Status = status, IsPublic = isPublic
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            _created.Add(incident.Id);
            return incident.Id;
        });
    }

    // ---------------- create ----------------

    [Fact]
    public async Task A_report_is_routed_saved_with_its_first_history_entry_and_the_institution_is_told()
    {
        var result = await CreateAsync(await RequestAsync(Roads, road: RoadClass.Local));

        Assert.True(result.Succeeded);
        await factory.WithDbAsync(async db =>
        {
            var incident = await db.Incidents.Include(i => i.Photos).Include(i => i.History).Include(i => i.Notifications).SingleAsync(i => i.Id == result.Incident!.Id);
            var yunusemre = await db.Institutions.SingleAsync(i => i.Name == "Yunusemre Belediyesi");

            Assert.Equal(yunusemre.Id, incident.InstitutionId);
            Assert.Equal(RoutingSource.Rule, incident.RoutedVia);
            Assert.Equal(IncidentStatus.New, incident.Status);
            Assert.Equal(RoadClass.Local, incident.RoadClass);
            Assert.Equal("Yolda büyük bir çukur var.", incident.Description);

            var photo = Assert.Single(incident.Photos);
            Assert.Equal(PhotoType.Before, photo.Type);
            Assert.True(File.Exists(Path.Combine(factory.UploadsRoot, photo.FilePath)));

            var created = Assert.Single(incident.History);
            Assert.Equal(HistoryType.Created, created.Type);
            Assert.Equal(yunusemre.Id, created.ToInstitutionId);

            // every active user of the institution gets one notification; the citizen gets none
            var clerks = await db.Users.Where(u => u.InstitutionId == yunusemre.Id && u.IsActive).Select(u => u.Id).ToListAsync();
            Assert.NotEmpty(clerks);
            Assert.Equal(clerks.Order(), incident.Notifications.Select(n => n.UserId).Order());
            Assert.All(incident.Notifications, n => { Assert.Equal(NotificationType.IncidentAssigned, n.Type); Assert.False(n.IsRead); });
        });
    }

    [Fact]
    public async Task A_report_without_a_rule_goes_to_the_coordinator_institution()
    {
        var result = await CreateAsync(await RequestAsync(AbandonedVehicle));
        await factory.WithDbAsync(async db =>
        {
            var incident = await db.Incidents.Include(i => i.Institution).SingleAsync(i => i.Id == result.Incident!.Id);
            Assert.Equal("Manisa Büyükşehir Belediyesi", incident.Institution!.Name);
            Assert.Equal(RoutingSource.CategoryDefault, incident.RoutedVia);
        });
    }

    [Fact]
    public async Task A_report_nobody_is_responsible_for_waits_in_the_admin_queue_and_the_admins_are_told()
    {
        var result = await CreateAsync(await RequestAsync(Noise, road: null));
        await factory.WithDbAsync(async db =>
        {
            var incident = await db.Incidents.Include(i => i.Notifications).Include(i => i.History).SingleAsync(i => i.Id == result.Incident!.Id);
            Assert.Null(incident.InstitutionId);
            Assert.Null(incident.RoutedVia);
            Assert.Null(incident.History.Single().ToInstitutionId);

            var admin = await db.Users.SingleAsync(u => u.Email == AppFactory.AdminEmail);
            Assert.Contains(incident.Notifications, n => n.UserId == admin.Id && n.Type == NotificationType.IncidentAssigned);
        });
    }

    [Fact]
    public async Task The_description_and_address_are_trimmed_and_the_privacy_choice_is_kept()
    {
        var request = await RequestAsync(description: "  çukur  ", address: "  Cadde 5 ");
        var result = await CreateAsync(request with { IsPublic = false });
        Assert.Equal("çukur", result.Incident!.Description);
        Assert.Equal("Cadde 5", result.Incident.Address);
        Assert.False(result.Incident.IsPublic);
    }

    [Fact]
    public async Task Up_to_four_photos_are_accepted()
    {
        var four = await CreateAsync(await RequestAsync(photos: p => p.AddRange([TestFiles.Jpeg("b.jpg"), TestFiles.Jpeg("c.jpg"), TestFiles.Jpeg("d.jpg")])));
        Assert.True(four.Succeeded);
        Assert.Equal(4, four.Incident!.Photos.Count);
    }

    [Fact]
    public async Task Nothing_is_saved_when_a_rule_is_broken()
    {
        var before = await IncidentCountAsync();

        var noPhoto = await CreateAsync(await RequestAsync(photos: p => p.Clear()));
        var fivePhotos = await CreateAsync(await RequestAsync(photos: p => p.AddRange([TestFiles.Jpeg("b.jpg"), TestFiles.Jpeg("c.jpg"), TestFiles.Jpeg("d.jpg"), TestFiles.Jpeg("e.jpg")])));
        var notAnImage = await CreateAsync(await RequestAsync(photos: p => p.Add(TestFiles.NotAnImage())));
        var tooLarge = await CreateAsync(await RequestAsync(photos: p => p.Add(TestFiles.TooLarge())));
        var noDescription = await CreateAsync(await RequestAsync(description: "   "));
        var longDescription = await CreateAsync(await RequestAsync(description: new string('a', IncidentReportService.MaxDescriptionLength + 1)));
        var noAddress = await CreateAsync(await RequestAsync(address: " "));
        var unknownCategory = await CreateAsync(await RequestAsync(categoryId: 9999));
        var unknownDistrict = await CreateAsync(await RequestAsync(districtId: 9999));
        var izmir = await CreateAsync(await RequestAsync(lat: 38.42, lng: 27.14));
        var notANumber = await CreateAsync(await RequestAsync(lat: double.NaN));

        Assert.Equal(CreateIncidentError.NoPhoto, noPhoto.Error);
        Assert.Equal(CreateIncidentError.TooManyPhotos, fivePhotos.Error);
        Assert.Equal((CreateIncidentError.PhotoInvalid, PhotoValidationResult.InvalidType), (notAnImage.Error, notAnImage.PhotoProblem));
        Assert.Equal((CreateIncidentError.PhotoInvalid, PhotoValidationResult.TooLarge), (tooLarge.Error, tooLarge.PhotoProblem));
        Assert.Equal(CreateIncidentError.DescriptionInvalid, noDescription.Error);
        Assert.Equal(CreateIncidentError.DescriptionInvalid, longDescription.Error);
        Assert.Equal(CreateIncidentError.AddressInvalid, noAddress.Error);
        Assert.Equal(CreateIncidentError.CategoryNotFound, unknownCategory.Error);
        Assert.Equal(CreateIncidentError.PlaceNotFound, unknownDistrict.Error);
        Assert.Equal(CreateIncidentError.OutsideServiceArea, izmir.Error);
        Assert.Equal(CreateIncidentError.OutsideServiceArea, notANumber.Error);
        Assert.Equal(before, await IncidentCountAsync());

        var spaced = await CreateAsync(await RequestAsync(description: string.Join(" ", Enumerable.Repeat("abcde", 200)))); // 1000 letters
        Assert.Equal(CreateIncidentError.None, spaced.Error);
    }

    [Fact]
    public async Task A_valid_photo_is_not_kept_when_another_photo_of_the_report_is_refused()
    {
        var folder = Path.Combine(factory.UploadsRoot, "uploads", "incidents");
        var filesBefore = Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length : 0;

        await CreateAsync(await RequestAsync(photos: p => p.Add(TestFiles.NotAnImage())));

        var filesAfter = Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length : 0;
        Assert.Equal(filesBefore, filesAfter); // every photo is checked before the first one is stored
    }

    // ---------------- support ----------------

    private async Task<(int Open, string Owner)> OpenPublicIncidentOfElifAsync()
        => await factory.WithDbAsync(async db =>
        {
            var incident = await db.Incidents.Where(i => i.Citizen.Email == AppFactory.CitizenEmail && i.IsPublic
                    && i.Status != IncidentStatus.Solved && i.Status != IncidentStatus.Rejected
                    && !i.Supports.Any(s => s.User.Email == MertEmail)).OrderBy(i => i.Id).FirstAsync(); // Mert has not supported it yet
            return (incident.Id, incident.CitizenId);
        });

    private async Task<SupportResult> ToggleAsync(int incidentId, string email)
    {
        var userId = await UserIdAsync(email);
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IncidentReportService>().ToggleSupportAsync(incidentId, userId);
    }

    [Fact]
    public async Task A_second_click_takes_the_support_back()
    {
        var (incidentId, _) = await OpenPublicIncidentOfElifAsync();
        var before = await factory.WithDbAsync(db => db.Supports.CountAsync(s => s.IncidentId == incidentId));

        var added = await ToggleAsync(incidentId, MertEmail);
        var removed = await ToggleAsync(incidentId, MertEmail);

        Assert.Equal(SupportOutcome.Added, added.Outcome);
        Assert.Equal(before + 1, added.Count);
        Assert.Equal(SupportOutcome.Removed, removed.Outcome);
        Assert.Equal(before, removed.Count);
    }

    [Fact]
    public async Task A_citizen_can_support_and_unsupport_their_own_incident()
    {
        var (incidentId, _) = await OpenPublicIncidentOfElifAsync();
        var added = await ToggleAsync(incidentId, AppFactory.CitizenEmail);
        Assert.Equal(SupportOutcome.Added, added.Outcome);
        Assert.True(await factory.WithDbAsync(async db => await db.Supports.AnyAsync(s => s.IncidentId == incidentId && s.User.Email == AppFactory.CitizenEmail)));
        Assert.Equal(SupportOutcome.Removed, (await ToggleAsync(incidentId, AppFactory.CitizenEmail)).Outcome);
    }

    [Fact]
    public async Task A_closed_incident_cannot_be_supported_or_unsupported()
    {
        var closedId = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && i.Status == IncidentStatus.Solved).OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());
        var before = await factory.WithDbAsync(db => db.Supports.CountAsync(s => s.IncidentId == closedId));

        var result = await ToggleAsync(closedId, MertEmail);

        Assert.Equal(SupportOutcome.Closed, result.Outcome);
        Assert.Equal(before, await factory.WithDbAsync(db => db.Supports.CountAsync(s => s.IncidentId == closedId)));
    }

    [Fact]
    public async Task A_private_or_unknown_incident_cannot_be_supported()
    {
        var privateId = await factory.WithDbAsync(db => db.Incidents.Where(i => !i.IsPublic).Select(i => i.Id).FirstAsync());
        Assert.Equal(SupportOutcome.NotFound, (await ToggleAsync(privateId, MertEmail)).Outcome);
        Assert.Equal(SupportOutcome.NotFound, (await ToggleAsync(999_999, MertEmail)).Outcome);
    }

    // ---------------- the support endpoint ----------------

    [Fact]
    public async Task The_support_endpoint_answers_with_json_and_the_rules_are_enforced_on_the_server()
    {
        var (open, _) = await OpenPublicIncidentOfElifAsync();
        var closedId = await factory.WithDbAsync(db => db.Incidents.Where(i => i.IsPublic && i.Status == IncidentStatus.Solved).OrderBy(i => i.Id).Select(i => i.Id).FirstAsync());

        using var mert = await HttpHelpers.SignedInClientAsync(factory, MertEmail, AppFactory.DemoPassword);

        var added = await HttpHelpers.PostJsonAsync(mert, "/Profile", $"/Explore/Support/{open}");
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        using (var json = JsonDocument.Parse(await added.Content.ReadAsStringAsync()))
        {
            Assert.True(json.RootElement.GetProperty("supported").GetBoolean());
            Assert.True(json.RootElement.GetProperty("count").GetInt32() >= 1);
        }

        var removed = await HttpHelpers.PostJsonAsync(mert, "/Profile", $"/Explore/Support/{open}");
        using (var json = JsonDocument.Parse(await removed.Content.ReadAsStringAsync()))
            Assert.False(json.RootElement.GetProperty("supported").GetBoolean());

        var closed = await HttpHelpers.PostJsonAsync(mert, "/Profile", $"/Explore/Support/{closedId}");
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        Assert.Contains("closed", await closed.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await HttpHelpers.PostJsonAsync(mert, "/Profile", "/Explore/Support/999999")).StatusCode);

        using var elif = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var own = await HttpHelpers.PostJsonAsync(elif, "/Profile", $"/Explore/Support/{open}");   // the owner may support too
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        using (var json = JsonDocument.Parse(await own.Content.ReadAsStringAsync()))
            Assert.True(json.RootElement.GetProperty("supported").GetBoolean());
        await HttpHelpers.PostJsonAsync(elif, "/Profile", $"/Explore/Support/{open}");   // take it back
    }

    [Fact]
    public async Task The_support_endpoint_needs_a_citizen_and_the_anti_forgery_token()
    {
        var (open, _) = await OpenPublicIncidentOfElifAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().PostAsync($"/Explore/Support/{open}", null)).StatusCode);

        using var mert = await HttpHelpers.SignedInClientAsync(factory, MertEmail, AppFactory.DemoPassword);
        Assert.Equal(HttpStatusCode.BadRequest, (await mert.PostAsync($"/Explore/Support/{open}", null)).StatusCode);

        using var clerk = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(await HttpHelpers.PostJsonAsync(clerk, "/Profile", $"/Explore/Support/{open}")));
    }

    // ---------------- duplicate hint ----------------

    [Fact]
    public async Task The_hint_uses_a_150_metre_circle()
    {
        var inside = await AddIncidentAsync(MertEmail, Roads, 149);
        var outside = await AddIncidentAsync(MertEmail, Roads, 151);

        var nearby = await FindAsync(Roads);

        Assert.Contains(nearby, n => n.Id == inside);
        Assert.DoesNotContain(nearby, n => n.Id == outside);
        Assert.InRange(nearby.Single(n => n.Id == inside).Meters, 148, 150);
    }

    [Fact]
    public async Task The_hint_leaves_out_other_categories_closed_private_and_own_incidents()
    {
        var wanted = await AddIncidentAsync(MertEmail, Roads, 40);
        await AddIncidentAsync(MertEmail, Pavement, 10);                                  // other category
        await AddIncidentAsync(MertEmail, Roads, 20, IncidentStatus.Solved);              // closed
        await AddIncidentAsync(MertEmail, Roads, 25, IncidentStatus.Rejected);            // closed
        await AddIncidentAsync(MertEmail, Roads, 30, isPublic: false);                    // private: its existence is not shown
        await AddIncidentAsync(AppFactory.CitizenEmail, Roads, 15);                       // the citizen's own

        var nearby = await FindAsync(Roads);

        Assert.Equal([wanted], nearby.Select(n => n.Id));
    }

    [Fact]
    public async Task The_hint_shows_the_three_nearest_first()
    {
        var far = await AddIncidentAsync(MertEmail, Roads, 120);
        var near = await AddIncidentAsync(MertEmail, Roads, 10);
        var middle = await AddIncidentAsync(MertEmail, Roads, 60);
        var farther = await AddIncidentAsync(MertEmail, Roads, 140);

        var nearby = await FindAsync(Roads);

        Assert.Equal([near, middle, far], nearby.Select(n => n.Id));
        Assert.DoesNotContain(nearby, n => n.Id == farther);
    }

    [Fact]
    public async Task The_hint_carries_what_the_card_needs()
    {
        var id = await AddIncidentAsync(MertEmail, Roads, 30);
        await factory.WithDbAsync(async db =>
        {
            db.Supports.Add(new Support { IncidentId = id, UserId = await UserIdAsync(AppFactory.CitizenEmail) });
            db.Supports.Add(new Support { IncidentId = id, UserId = await UserIdAsync("zeynep@example.com") });
            await db.SaveChangesAsync();
        });

        var item = (await FindAsync(Roads)).Single(n => n.Id == id);

        Assert.Equal(2, item.SupportCount);
        Assert.True(item.IsSupported); // the searching citizen (Elif) supports it already
        Assert.Equal(IncidentStatus.New, item.Status);
        Assert.InRange(item.Meters, 29, 31);
    }

    [Fact]
    public async Task The_nearby_endpoint_is_for_citizens_and_returns_what_the_wizard_shows()
    {
        var id = await AddIncidentAsync(MertEmail, Roads, 50);
        var category = await CategoryIdAsync(Roads);
        var url = FormattableString.Invariant($"/Lookup/NearbyIncidents?lat={BaseLat}&lng={BaseLng}&categoryId={category}");

        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowser().GetAsync(url)).StatusCode);

        using var elif = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var response = await elif.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var item = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetInt32());
        Assert.Equal("Yeni", item.GetProperty("statusLabel").GetString());
        Assert.Equal(50, item.GetProperty("meters").GetInt32());
        Assert.Equal(0, item.GetProperty("supportCount").GetInt32());
        Assert.Equal($"/Explore/Details/{id}", item.GetProperty("detailUrl").GetString());
    }

    private async Task<List<NearbyIncident>> FindAsync(int categorySortOrder)
    {
        var category = await CategoryIdAsync(categorySortOrder);
        var citizen = await UserIdAsync(AppFactory.CitizenEmail);
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IncidentReportService>().FindNearbyAsync(BaseLat, BaseLng, category, citizen);
    }
}
