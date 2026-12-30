using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E2 / E3: the institution panel pages: dashboard numbers, request list, map, details with its three forms, data isolation.</summary>
[Collection(IntegrationCollection.Name)]
public class InstitutionPanelTests(AppFactory factory)
{
    private static string TableOf(string html)
    {
        var start = html.IndexOf("<tbody>", StringComparison.Ordinal);
        return html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
    }

    private Task<Incident> LoadAsync(int id)
        => factory.WithDbAsync(db => db.Incidents.AsNoTracking().Include(i => i.History).Include(i => i.Photos).Include(i => i.Messages).SingleAsync(i => i.Id == id));

    private async Task<(Institution A, Institution B, HttpClient ClientA, HttpClient ClientB)> TwoInstitutionsAsync(AdminTestScope scope)
    {
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        await scope.AddInstitutionUserAsync(a.Id, "usera");
        await scope.AddInstitutionUserAsync(b.Id, "userb");
        var clientA = await HttpHelpers.SignedInClientAsync(factory, scope.Email("usera"), AdminTestScope.UserPassword);
        var clientB = await HttpHelpers.SignedInClientAsync(factory, scope.Email("userb"), AdminTestScope.UserPassword);
        return (a, b, clientA, clientB);
    }

    // ---------------- Access and isolation ----------------

    public static TheoryData<string> InstitutionPages => new()
    {
        "/Institution", "/Institution/Incidents", "/Institution/Incidents/Map", "/Institution/Incidents/MapData", "/Institution/Incidents/Details/1"
    };

    [Theory]
    [MemberData(nameof(InstitutionPages))]
    public async Task Visitors_citizens_and_admins_cannot_open_the_institution_pages(string url)
    {
        var anonymous = await factory.CreateBrowser().GetAsync(url);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(anonymous));

        foreach (var (email, password) in new[] { (AppFactory.CitizenEmail, AppFactory.DemoPassword), (AppFactory.AdminEmail, AppFactory.AdminPassword) })
        {
            using var client = await HttpHelpers.SignedInClientAsync(factory, email, password);
            var response = await client.GetAsync(url);
            Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
        }
    }

    [Fact]
    public async Task Another_institutions_request_is_a_404_everywhere_and_is_never_changed()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, b, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var bIncident = await scope.AddIncidentAsync(b.Id, suffix: "OnlyB");
        await scope.AddIncidentAsync(a.Id, suffix: "OnlyA");

        // Reading
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.GetAsync($"/Institution/Incidents/Details/{bIncident.Id}")).StatusCode);
        Assert.Equal(IncidentStatus.New, (await LoadAsync(bIncident.Id)).Status); // looking at it did not even mark it as reviewed
        var list = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents"));
        Assert.Contains(scope.Name("OnlyA"), list);
        Assert.DoesNotContain(scope.Name("OnlyB"), list);
        var map = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents/MapData"));
        Assert.Contains(scope.Name("OnlyA"), map);
        Assert.DoesNotContain(scope.Name("OnlyB"), map);

        // Changing: the id comes from the route, the institution from the sign-in
        var page = "/Institution/Incidents";
        var status = await HttpHelpers.PostFormAsync(clientA, page, $"/Institution/Incidents/UpdateStatus/{bIncident.Id}",
            new Dictionary<string, string> { ["statusForm.Status"] = "InProgress", ["InstitutionId"] = AdminHttp.Id(b.Id) });
        var transfer = await HttpHelpers.PostFormAsync(clientA, page, $"/Institution/Incidents/Transfer/{bIncident.Id}",
            new Dictionary<string, string> { ["transferForm.TargetInstitutionId"] = AdminHttp.Id(a.Id), ["transferForm.Note"] = "steal" });
        Assert.All(new[] { status, transfer }, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));

        var after = await LoadAsync(bIncident.Id);
        Assert.Equal(b.Id, after.InstitutionId);
        Assert.Equal(IncidentStatus.New, after.Status);
        Assert.Empty(after.History);
        Assert.Empty(after.Messages);

        // The rightful owner still sees it
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync($"/Institution/Incidents/Details/{bIncident.Id}")).StatusCode);
    }

    [Fact]
    public async Task An_unassigned_request_is_not_visible_to_an_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (_, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var unassigned = await scope.AddIncidentAsync(null, suffix: "Nobody");

        Assert.Equal(HttpStatusCode.NotFound, (await clientA.GetAsync($"/Institution/Incidents/Details/{unassigned.Id}")).StatusCode);
        Assert.DoesNotContain(scope.Name("Nobody"), await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents")));
    }

    // ---------------- Details and the three forms ----------------

    [Fact]
    public async Task Opening_a_new_request_marks_it_as_under_review_with_a_toast_only_the_first_time()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Fresh");

        var first = await AdminHttp.TextAsync(await clientA.GetAsync($"/Institution/Incidents/Details/{incident.Id}"));
        Assert.Contains("Talep ilk kez açıldı ve “İncelemede” olarak işaretlendi.", first);
        Assert.Equal(IncidentStatus.UnderReview, (await LoadAsync(incident.Id)).Status);

        // The details page: facts, the three tabs, the timeline with the system entry
        Assert.Contains(scope.Name("Fresh"), first);
        Assert.Contains("Test Mah., Yunusemre / Manisa", first);
        Assert.Contains("data-status-form", first);
        Assert.Contains("data-transfer-form", first);
        Assert.DoesNotContain("data-message-form", first);   // messaging has its own page
        Assert.DoesNotContain("data-tab=\"msg\"", first);
        Assert.Contains($"/Institution/Messages/Thread/{incident.Id}", first);   // a button to the conversation instead
        Assert.Contains("Elif Yılmaz", first); // the citizen's name for the institution
        Assert.Contains("class=\"timeline\"", first);
        Assert.Contains("İncelemede", first); // the status badge / timeline entry

        var second = await AdminHttp.TextAsync(await clientA.GetAsync($"/Institution/Incidents/Details/{incident.Id}"));
        Assert.DoesNotContain("Talep ilk kez açıldı", second);
        Assert.Single((await LoadAsync(incident.Id)).History);
    }

    [Fact]
    public async Task The_status_form_shows_errors_and_saves_nothing_when_it_is_incomplete()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.UnderReview);
        var url = $"/Institution/Incidents/Details/{incident.Id}";
        var post = $"/Institution/Incidents/UpdateStatus/{incident.Id}";

        var noStatus = await AdminHttp.PostMultipartAsync(clientA, url, post, new Dictionary<string, string> { ["statusForm.Note"] = "x" });
        Assert.Equal(HttpStatusCode.OK, noStatus.StatusCode);
        Assert.Contains("field-validation-error", await AdminHttp.TextAsync(noStatus));

        var rejectedNoNote = await AdminHttp.PostMultipartAsync(clientA, url, post, new Dictionary<string, string> { ["statusForm.Status"] = "Rejected", ["statusForm.Note"] = "" });
        var text = await AdminHttp.TextAsync(rejectedNoNote);
        Assert.Equal(HttpStatusCode.OK, rejectedNoNote.StatusCode);
        Assert.Contains("Bu işlem için not zorunludur.", text);
        Assert.Contains("data-status-form", text); // the page is shown again, on the status tab

        var forced = await AdminHttp.PostMultipartAsync(clientA, url, post, new Dictionary<string, string> { ["statusForm.Status"] = "New" });
        Assert.Equal(HttpStatusCode.OK, forced.StatusCode);
        Assert.Contains("Geçersiz değer.", await AdminHttp.TextAsync(forced));

        var garbage = await AdminHttp.PostMultipartAsync(clientA, url, post, new Dictionary<string, string> { ["statusForm.Status"] = "Hacked" });
        Assert.Equal(HttpStatusCode.OK, garbage.StatusCode);

        var badPhoto = await AdminHttp.PostMultipartAsync(clientA, url, post, new Dictionary<string, string> { ["statusForm.Status"] = "Solved" },
            ("statusForm.AfterPhoto", "notes.txt", "text/plain", "hello"u8.ToArray()));
        Assert.Contains("notes.txt: yalnızca JPG, PNG veya WEBP yüklenebilir.", await AdminHttp.TextAsync(badPhoto));

        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.UnderReview, saved.Status);
        Assert.Empty(saved.History);
        Assert.Empty(saved.Photos);
    }

    [Fact]
    public async Task Solving_with_an_after_photo_and_reopening_work_in_the_browser_flow()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress);
        var url = $"/Institution/Incidents/Details/{incident.Id}";

        var solve = await AdminHttp.PostMultipartAsync(clientA, url, $"/Institution/Incidents/UpdateStatus/{incident.Id}",
            new Dictionary<string, string> { ["statusForm.Status"] = "Solved", ["statusForm.Note"] = "Yol onarıldı" },
            ("statusForm.AfterPhoto", "after.png", "image/png", LogoFiles.Png));

        Assert.Equal(HttpStatusCode.Redirect, solve.StatusCode);
        Assert.Equal($"/Institution/Incidents/Details/{incident.Id}?tab=status", HttpHelpers.RedirectPath(solve));
        var solved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.Solved, solved.Status);
        Assert.NotNull(solved.SolvedAt);
        var photo = Assert.Single(solved.Photos);
        Assert.Equal(PhotoType.After, photo.Type);

        var page = await AdminHttp.TextAsync(await clientA.GetAsync(HttpHelpers.RedirectPath(solve)));
        Assert.Contains("Durum güncellendi: Çözüldü", page);
        Assert.Contains("Yol onarıldı", page); // the note is on the timeline
        Assert.Contains($"/{photo.FilePath}", page); // the after photo is shown
        Assert.Contains("Talep kapalı. Gerekirse yeniden işleme alabilirsiniz.", page);

        var reopen = await AdminHttp.PostMultipartAsync(clientA, url, $"/Institution/Incidents/UpdateStatus/{incident.Id}",
            new Dictionary<string, string> { ["statusForm.Status"] = "InProgress" });
        Assert.Equal(HttpStatusCode.Redirect, reopen.StatusCode);
        Assert.Equal(IncidentStatus.InProgress, (await LoadAsync(incident.Id)).Status);

        // Notifications reached the citizen
        var notified = await factory.WithDbAsync(db => db.Notifications.CountAsync(n => n.IncidentId == incident.Id && n.Type == NotificationType.StatusChanged));
        Assert.Equal(2, notified);
    }

    [Fact]
    public async Task The_solution_photo_can_be_replaced_removed_and_added_again()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress);
        var url = $"/Institution/Incidents/Details/{incident.Id}";
        var set = $"/Institution/Incidents/SetAfterPhoto/{incident.Id}";
        var remove = $"/Institution/Incidents/RemoveAfterPhoto/{incident.Id}";
        var photo = ("afterPhoto", "after.png", "image/png", LogoFiles.Png);
        var none = new Dictionary<string, string>();

        // not offered and not accepted while the request is still open
        Assert.DoesNotContain("SetAfterPhoto", await AdminHttp.TextAsync(await clientA.GetAsync(url)));
        await AdminHttp.PostMultipartAsync(clientA, url, set, none, photo);
        Assert.Empty((await LoadAsync(incident.Id)).Photos);

        await AdminHttp.PostMultipartAsync(clientA, url, $"/Institution/Incidents/UpdateStatus/{incident.Id}",
            new Dictionary<string, string> { ["statusForm.Status"] = "Solved" });
        // closed without a photo: the reader is told none was added, not that one is on its way
        var detail = $"/Explore/Details/{incident.Id}";
        var closed = await AdminHttp.TextAsync(await factory.CreateClient().GetAsync(detail));
        Assert.Contains("Çözüm fotoğrafı eklenmedi", closed);
        Assert.DoesNotContain("Çözüm fotoğrafı bekleniyor", closed);
        Assert.DoesNotContain("Önce/sonra", closed);

        var page = await AdminHttp.TextAsync(await clientA.GetAsync(url));
        Assert.Contains("SetAfterPhoto", page);
        Assert.DoesNotContain("RemoveAfterPhoto", page);

        Assert.Equal(HttpStatusCode.Redirect, (await AdminHttp.PostMultipartAsync(clientA, url, set, none, photo)).StatusCode);
        var first = Assert.Single((await LoadAsync(incident.Id)).Photos);
        Assert.Equal(PhotoType.After, first.Type);

        // with a photo there is only "remove": the upload comes back after it
        var withPhoto = await AdminHttp.TextAsync(await clientA.GetAsync(url));
        Assert.DoesNotContain("SetAfterPhoto", withPhoto);
        Assert.Contains("RemoveAfterPhoto", withPhoto);

        await AdminHttp.PostMultipartAsync(clientA, url, set, none, photo);
        var second = Assert.Single((await LoadAsync(incident.Id)).Photos);
        Assert.NotEqual(first.FilePath, second.FilePath);
        Assert.False(File.Exists(Path.Combine(factory.UploadsRoot, first.FilePath)));
        Assert.True(File.Exists(Path.Combine(factory.UploadsRoot, second.FilePath)));

        // a rejected file changes nothing
        await AdminHttp.PostMultipartAsync(clientA, url, set, none, ("afterPhoto", "notes.txt", "text/plain", "hello"u8.ToArray()));
        Assert.Equal(second.FilePath, Assert.Single((await LoadAsync(incident.Id)).Photos).FilePath);

        // another institution can neither replace nor remove it
        Assert.Equal(HttpStatusCode.NotFound, (await AdminHttp.PostMultipartAsync(clientB, "/Institution/Incidents", set, none, photo)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await HttpHelpers.PostFormAsync(clientB, "/Institution/Incidents", remove, none)).StatusCode);
        Assert.Single((await LoadAsync(incident.Id)).Photos);

        Assert.Equal(HttpStatusCode.Redirect, (await HttpHelpers.PostFormAsync(clientA, url, remove, none)).StatusCode);
        Assert.Empty((await LoadAsync(incident.Id)).Photos);
        Assert.False(File.Exists(Path.Combine(factory.UploadsRoot, second.FilePath)));

        await AdminHttp.PostMultipartAsync(clientA, url, set, none, photo);
        Assert.Single((await LoadAsync(incident.Id)).Photos);
    }

    [Fact]
    public async Task Transferring_in_the_browser_flow_removes_the_request_from_the_list_and_adds_it_to_the_other_one()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, b, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Move");
        var url = $"/Institution/Incidents/Details/{incident.Id}";

        var form = await AdminHttp.TextAsync(await clientA.GetAsync(url));
        Assert.Contains($"<option value=\"{b.Id}\"", form);
        Assert.DoesNotContain($"<option value=\"{a.Id}\"", form); // the own institution is not a target

        var invalid = await HttpHelpers.PostFormAsync(clientA, url, $"/Institution/Incidents/Transfer/{incident.Id}",
            new Dictionary<string, string> { ["transferForm.TargetInstitutionId"] = AdminHttp.Id(b.Id), ["transferForm.Note"] = "" });
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        Assert.Contains("Bu işlem için not zorunludur.", await AdminHttp.TextAsync(invalid));

        var done = await HttpHelpers.PostFormAsync(clientA, url, $"/Institution/Incidents/Transfer/{incident.Id}",
            new Dictionary<string, string> { ["transferForm.TargetInstitutionId"] = AdminHttp.Id(b.Id), ["transferForm.Note"] = "Bu iş bizim değil" });
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        Assert.Equal("/Institution/Incidents", HttpHelpers.RedirectPath(done));

        var list = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents"));
        Assert.Contains("Talep aktarıldı", list);
        Assert.DoesNotContain(scope.Name("Move"), TableOf(list));
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.GetAsync(url)).StatusCode);

        var inB = await AdminHttp.TextAsync(await clientB.GetAsync("/Institution/Incidents"));
        Assert.Contains(scope.Name("Move"), TableOf(inB));
        var detailsB = await AdminHttp.TextAsync(await clientB.GetAsync(url));
        Assert.Contains("Bu iş bizim değil", detailsB); // the note is on the timeline for the new institution too
    }

    [Fact]
    public async Task A_closed_request_shows_a_hint_instead_of_the_transfer_form()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, solvedAt: DateTime.UtcNow);

        var page = await AdminHttp.TextAsync(await clientA.GetAsync($"/Institution/Incidents/Details/{incident.Id}"));

        Assert.DoesNotContain("data-transfer-form", page);
        Assert.Contains("data-status-form", page);
        var forced = await HttpHelpers.PostFormAsync(clientA, "/Institution/Incidents", $"/Institution/Incidents/Transfer/{incident.Id}",
            new Dictionary<string, string> { ["transferForm.TargetInstitutionId"] = AdminHttp.Id(1), ["transferForm.Note"] = "x" });
        Assert.NotEqual(HttpStatusCode.Redirect, forced.StatusCode);
    }

    // ---------------- List, filters, map ----------------

    [Fact]
    public async Task The_list_is_paged_by_twenty_newest_first_and_keeps_the_filters_in_the_page_links()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var baseTime = DateTime.UtcNow.AddDays(-10);
        for (var i = 0; i < 25; i++) await scope.AddIncidentAsync(a.Id, IncidentStatus.UnderReview, $"Row{i:00}", createdAt: baseTime.AddMinutes(i));
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, "Closed", createdAt: baseTime);

        var first = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents?status=UnderReview"));
        Assert.Contains("25 kayıttan 1–20 arası gösteriliyor", first);
        Assert.Contains(scope.Name("Row24"), TableOf(first)); // newest first
        Assert.DoesNotContain(scope.Name("Row04"), TableOf(first));
        Assert.DoesNotContain(scope.Name("Closed"), TableOf(first));
        Assert.Contains("status=UnderReview&amp;page=2", await clientA.GetStringAsync("/Institution/Incidents?status=UnderReview"));

        var second = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents?status=UnderReview&page=2"));
        Assert.Contains("25 kayıttan 21–25 arası gösteriliyor", second);
        Assert.Contains(scope.Name("Row00"), TableOf(second));

        var beyond = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents?status=UnderReview&page=99"));
        Assert.Contains("25 kayıttan 21–25 arası gösteriliyor", beyond);
    }

    [Fact]
    public async Task The_list_filters_by_category_status_and_local_date_range()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        // 2026-05-10 21:30 UTC is already 11 May in Istanbul (UTC+3)
        var early = await scope.AddIncidentAsync(a.Id, IncidentStatus.New, "Early", 1, createdAt: new DateTime(2026, 5, 10, 21, 30, 0, DateTimeKind.Utc));
        var late = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, "Late", 2, createdAt: new DateTime(2026, 5, 20, 9, 0, 0, DateTimeKind.Utc));
        var categoryOne = await factory.WithDbAsync(db => db.Categories.Where(c => c.SortOrder == 1).Select(c => c.Id).SingleAsync());

        async Task<string> Table(string query) => TableOf(await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents" + query)));

        var all = await Table("");
        Assert.Contains(scope.Name("Early"), all);
        Assert.Contains(scope.Name("Late"), all);

        var byCategory = await Table($"?categoryId={categoryOne}");
        Assert.Contains(scope.Name("Early"), byCategory);
        Assert.DoesNotContain(scope.Name("Late"), byCategory);

        var byStatus = await Table("?status=InProgress");
        Assert.Contains(scope.Name("Late"), byStatus);
        Assert.DoesNotContain(scope.Name("Early"), byStatus);

        var fromLocalDay = await Table("?from=2026-05-11&to=2026-05-11"); // the early one counts for 11 May local time
        Assert.Contains(scope.Name("Early"), fromLocalDay);
        Assert.DoesNotContain(scope.Name("Late"), fromLocalDay);
        var utcDay = await Table("?from=2026-05-10&to=2026-05-10");
        Assert.DoesNotContain(scope.Name("Early"), utcDay);

        var fromOnly = await Table("?from=2026-05-15");
        Assert.Contains(scope.Name("Late"), fromOnly);
        Assert.DoesNotContain(scope.Name("Early"), fromOnly);
        var toOnly = await Table("?to=2026-05-15");
        Assert.Contains(scope.Name("Early"), toOnly);
        Assert.DoesNotContain(scope.Name("Late"), toOnly);

        var combined = await Table($"?categoryId={categoryOne}&status=InProgress");
        Assert.DoesNotContain(scope.Name("Early"), combined);
        Assert.DoesNotContain(scope.Name("Late"), combined);
        Assert.Contains("Kayıt bulunamadı", combined);
        Assert.NotEqual(early.Id, late.Id);
    }

    [Theory]
    [InlineData("?status=Nonsense")]
    [InlineData("?status=99")]
    [InlineData("?from=not-a-date&to=2026-13-45")]
    [InlineData("?categoryId=2147483647")]
    [InlineData("?categoryId=abc")]
    [InlineData("?page=-4")]
    public async Task Garbage_in_the_query_string_is_ignored(string query)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        await scope.AddIncidentAsync(a.Id, suffix: "Shown");

        foreach (var path in new[] { "/Institution/Incidents", "/Institution/Incidents/Map", "/Institution/Incidents/MapData" })
        {
            var response = await clientA.GetAsync(path + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        Assert.Contains(scope.Name("Shown"), TableOf(await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents" + query))));
    }

    [Fact]
    public async Task The_map_data_lists_the_pins_of_the_institution_with_the_active_filters()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, b, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var open = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, "Open", latitude: 38.6111, longitude: 27.4222);
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, "Done");
        await scope.AddIncidentAsync(b.Id, IncidentStatus.InProgress, "Foreign");

        var json = await clientA.GetStringAsync("/Institution/Incidents/MapData?status=InProgress");
        using var document = JsonDocument.Parse(json);
        var pins = document.RootElement.EnumerateArray().ToList();

        var pin = Assert.Single(pins);
        Assert.Equal(open.Id, pin.GetProperty("id").GetInt32());
        Assert.Equal(38.6111, pin.GetProperty("lat").GetDouble(), 4);
        Assert.Equal(27.4222, pin.GetProperty("lng").GetDouble(), 4);
        Assert.Equal("InProgress", pin.GetProperty("status").GetString());
        Assert.Equal("İşlemde", pin.GetProperty("statusText").GetString());
        Assert.Equal("sun", pin.GetProperty("tone").GetString());
        Assert.StartsWith("bi-", pin.GetProperty("icon").GetString());
        Assert.Equal($"/Institution/Incidents/Details/{open.Id}", pin.GetProperty("url").GetString());

        // The map page points its script at the same filters
        var page = await AdminHttp.TextAsync(await clientA.GetAsync("/Institution/Incidents/Map?status=InProgress"));
        Assert.Contains("data-incident-map", page);
        Assert.Contains("/Institution/Incidents/MapData?status=InProgress", page);
        Assert.Contains("/lib/leaflet/leaflet.js", page);
    }

    [Fact]
    public async Task The_map_data_has_at_most_500_pins()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddInstitutionUserAsync(a.Id, "usera");
        await factory.WithDbAsync(async db =>
        {
            var template = await scope.AddIncidentAsync(a.Id, suffix: "Template");
            for (var i = 0; i < 505; i++)
            {
                db.Incidents.Add(new Incident
                {
                    CitizenId = template.CitizenId, CategoryId = template.CategoryId, InstitutionId = a.Id, Description = scope.Name("Bulk" + i),
                    Latitude = 38.6, Longitude = 27.4, Address = "x", CityId = template.CityId, DistrictId = template.DistrictId,
                    Status = IncidentStatus.New, CreatedAt = DateTime.UtcNow.AddMinutes(-i), UpdatedAt = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync();
        });
        using var client = await HttpHelpers.SignedInClientAsync(factory, scope.Email("usera"), AdminTestScope.UserPassword);

        using var document = JsonDocument.Parse(await client.GetStringAsync("/Institution/Incidents/MapData"));

        Assert.Equal(500, document.RootElement.GetArrayLength());
    }

    // ---------------- Dashboard ----------------

    [Fact]
    public async Task The_dashboard_numbers_count_only_the_own_requests()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        var now = DateTime.UtcNow;
        await scope.AddIncidentAsync(a.Id, IncidentStatus.New, "New1", 1, now.AddHours(-1));
        await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, "Prog", 1, now.AddDays(-5));
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, "Solved1", 2, now.AddDays(-10), solvedAt: now.AddDays(-8), rating: 4);
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, "Solved2", 1, now.AddDays(-6), solvedAt: now.AddDays(-5), rating: 5);
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Rejected, "Old", 2, now.AddDays(-40));
        await scope.AddIncidentAsync(b.Id, IncidentStatus.Solved, "Foreign", 1, now.AddDays(-3), solvedAt: now.AddDays(-1), rating: 1);

        // the service names categories in the current UI language; outside a request that is the culture of the machine, so pin Turkish
        var previousCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo("tr");
        using var scopeProvider = factory.Services.CreateScope();
        InstitutionDashboardStats stats;
        try { stats = await scopeProvider.ServiceProvider.GetRequiredService<StatsService>().GetInstitutionDashboardStatsAsync(a.Id); }
        finally { CultureInfo.CurrentUICulture = previousCulture; }

        Assert.Equal(5, stats.Total);
        Assert.Equal(1, stats.ByStatus[IncidentStatus.New]);
        Assert.Equal(0, stats.ByStatus[IncidentStatus.UnderReview]);
        Assert.Equal(1, stats.ByStatus[IncidentStatus.InProgress]);
        Assert.Equal(2, stats.ByStatus[IncidentStatus.Solved]);
        Assert.Equal(1, stats.ByStatus[IncidentStatus.Rejected]);
        Assert.Equal(5, stats.ByStatus.Count); // all five statuses are present, also with zero
        Assert.Equal(1.5, stats.AverageSolveDays!.Value, 2); // (2 days + 1 day) / 2
        Assert.Equal(4.5, stats.AverageRating!.Value, 2);
        Assert.Equal(2, stats.RatingCount);
        Assert.Equal(4, stats.Last30Days); // the 40 day old one is not in the last 30 days
        Assert.Equal(30, stats.Trend.Count);
        Assert.Equal(30, stats.TrendDays.Count);
        Assert.Equal(4, stats.Trend.Sum());
        Assert.Equal(stats.TrendDays[^1], DateOnly.FromDateTime(UrbanIssue.Web.Helpers.DateTimeHelper.ToLocal(DateTime.UtcNow)));
        Assert.Equal(("Çöp ve Atık", 3), (stats.ByCategory[0].Name, stats.ByCategory[0].Count)); // category 1: three requests
        Assert.Equal(2, stats.ByCategory[1].Count);
        Assert.Equal(5, stats.Recent.Count);
        Assert.Equal(IncidentStatus.New, stats.Recent[0].Status); // newest first
        Assert.True(stats.Recent.Zip(stats.Recent.Skip(1)).All(p => p.First.CreatedAt >= p.Second.CreatedAt));
    }

    [Fact]
    public async Task An_institution_without_requests_gets_empty_numbers_not_errors()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddInstitutionUserAsync(a.Id, "usera");

        using var provider = factory.Services.CreateScope();
        var stats = await provider.ServiceProvider.GetRequiredService<StatsService>().GetInstitutionDashboardStatsAsync(a.Id);
        Assert.Equal(0, stats.Total);
        Assert.Null(stats.AverageSolveDays);
        Assert.Null(stats.AverageRating);
        Assert.Empty(stats.ByCategory);
        Assert.Empty(stats.Recent);
        Assert.Equal(30, stats.Trend.Count);

        using var client = await HttpHelpers.SignedInClientAsync(factory, scope.Email("usera"), AdminTestScope.UserPassword);
        var page = await client.GetAsync("/Institution");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var text = await AdminHttp.TextAsync(page);
        Assert.Contains("–", text); // no average yet
        Assert.Contains("0 değerlendirme", text);
    }

    [Fact]
    public async Task The_dashboard_page_shows_the_counters_charts_and_latest_requests()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, _, clientA, clientB) = await TwoInstitutionsAsync(scope);
        using var _ = clientA; using var __ = clientB;
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.New, "Latest");

        var response = await clientA.GetAsync("/Institution");
        var text = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(a.Name, text);
        Assert.Contains("/Institution/Incidents?status=New", text); // counters link to the filtered list
        Assert.Equal(3, text.Split("data-chart=").Length - 1);
        Assert.Contains("chart.js", text);
        Assert.Contains(scope.Name("Latest"), text);
        Assert.Contains($"/Institution/Incidents/Details/{incident.Id}", text);
    }

    [Fact]
    public async Task The_list_page_of_a_seeded_institution_works_with_the_demo_data()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var list = await AdminHttp.TextAsync(await client.GetAsync("/Institution/Incidents"));
        Assert.Contains("Sorunlar", list);
        Assert.Contains("kayıttan", list);

        var map = await client.GetStringAsync("/Institution/Incidents/MapData");
        using var document = JsonDocument.Parse(map);
        Assert.True(document.RootElement.GetArrayLength() > 0);
    }
}
