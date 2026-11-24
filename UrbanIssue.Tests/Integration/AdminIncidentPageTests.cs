using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>E4: the admin pages of the incidents: list with the unassigned queue, map, details and the forms of the manage card.</summary>
[Collection(IntegrationCollection.Name)]
public partial class AdminIncidentPageTests(AppFactory factory)
{
    [GeneratedRegex("""<span class="n">(\d+)</span>""")]
    private static partial Regex QueueCountRegex();

    private static string TableOf(string html)
    {
        var start = html.IndexOf("<tbody>", StringComparison.Ordinal);
        return html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
    }

    private Task<Incident> LoadAsync(int id)
        => factory.WithDbAsync(db => db.Incidents.AsNoTracking().Include(i => i.History).Include(i => i.Comments).SingleAsync(i => i.Id == id));

    private Task<bool> ExistsAsync(int id) => factory.WithDbAsync(db => db.Incidents.AnyAsync(i => i.Id == id));


    // ---------------- Access ----------------

    public static TheoryData<string> AdminPages => new()
    {
        "/Admin", "/Admin/Incidents", "/Admin/Incidents/Map", "/Admin/Incidents/MapData", "/Admin/Incidents/Details/1",
        "/Admin/Citizens", "/Admin/Citizens/Details/x", "/Admin/Citizens/ResetPassword/x",
        "/Admin/ContactMessages", "/Admin/ContactMessages/Details/1"
    };

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task Only_admins_can_open_the_admin_pages(string url)
    {
        var anonymous = await factory.CreateBrowser().GetAsync(url);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(anonymous));

        foreach (var (email, password) in new[] { (AppFactory.CitizenEmail, AppFactory.DemoPassword), (AppFactory.InstitutionEmail, AppFactory.DemoPassword) })
        {
            using var client = await HttpHelpers.SignedInClientAsync(factory, email, password);
            var response = await client.GetAsync(url);
            Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(response));
        }
    }

    [Fact]
    public async Task Posting_without_the_anti_forgery_token_is_refused_and_changes_nothing()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(inst.Id, suffix: "Csrf");
        using var admin = await AdminHttp.AdminAsync(factory);

        foreach (var url in new[] { $"/Admin/Incidents/Delete/{incident.Id}", $"/Admin/Incidents/SetVisibility/{incident.Id}", $"/Admin/Incidents/UpdateStatus/{incident.Id}" })
        {
            var response = await admin.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["isPublic"] = "false" }));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.True(await ExistsAsync(incident.Id));
        Assert.True((await LoadAsync(incident.Id)).IsPublic);
    }

    // ---------------- List ----------------

    [Fact]
    public async Task The_list_shows_every_institutions_incidents_and_the_queue_tab_only_the_unassigned_ones()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var assigned = await scope.AddIncidentAsync(a.Id, suffix: "Assigned", createdAt: DateTime.UtcNow.AddMinutes(-1));
        var queued1 = await scope.AddIncidentAsync(null, suffix: "Queued1", createdAt: DateTime.UtcNow.AddMinutes(-2));
        var queued2 = await scope.AddIncidentAsync(null, suffix: "Queued2", createdAt: DateTime.UtcNow.AddMinutes(-3));
        using var admin = await AdminHttp.AdminAsync(factory);

        var all = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents?sort=newest"));
        var rows = TableOf(all);
        Assert.Contains(scope.Name("Assigned"), rows);
        Assert.Contains(scope.Name("Queued1"), rows);
        Assert.Contains(scope.Name("Queued2"), rows);
        Assert.Contains(a.Name, rows);
        Assert.Contains("Atanmamış", rows);

        var queueTab = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents?tab=unassigned&sort=newest"));
        rows = TableOf(queueTab);
        Assert.Contains(scope.Name("Queued1"), rows);
        Assert.Contains(scope.Name("Queued2"), rows);
        Assert.DoesNotContain(scope.Name("Assigned"), rows);
        Assert.DoesNotContain(a.Name, rows);

        // the number on the tab is the number of unassigned incidents in the database (and in the queue list)
        var unassignedInDb = await factory.WithDbAsync(db => db.Incidents.CountAsync(i => i.InstitutionId == null));
        Assert.Equal(unassignedInDb, int.Parse(QueueCountRegex().Match(all).Groups[1].Value));
        Assert.Contains($"{unassignedInDb} kayıttan", queueTab);
        Assert.Contains($"{unassignedInDb} sorun kurum ataması bekliyor", all); // the alert above the list
    }

    [Fact]
    public async Task The_list_filters_by_institution_category_and_status_and_ignores_garbage()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        await scope.AddIncidentAsync(a.Id, IncidentStatus.New, suffix: "AllNew", categorySortOrder: 1);
        await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, suffix: "AllSolved", categorySortOrder: 2, solvedAt: DateTime.UtcNow);
        await scope.AddIncidentAsync(b.Id, IncidentStatus.New, suffix: "OfB", categorySortOrder: 1);
        var category2 = await factory.WithDbAsync(db => db.Categories.Where(c => c.SortOrder == 2).Select(c => c.Id).SingleAsync());
        using var admin = await AdminHttp.AdminAsync(factory);

        var ofA = TableOf(await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={a.Id}&sort=newest")));
        Assert.Contains(scope.Name("AllNew"), ofA);
        Assert.DoesNotContain(scope.Name("AllSolved"), ofA);   // the active tab lists the open requests
        Assert.DoesNotContain(scope.Name("OfB"), ofA);

        var solvedOfA = TableOf(await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={a.Id}&status=Solved&state=solved")));
        Assert.Contains(scope.Name("AllSolved"), solvedOfA);
        Assert.DoesNotContain(scope.Name("AllNew"), solvedOfA);

        var categoryOfA = TableOf(await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={a.Id}&categoryId={category2}&state=solved")));
        Assert.Contains(scope.Name("AllSolved"), categoryOfA);
        Assert.DoesNotContain(scope.Name("AllNew"), categoryOfA);

        // unknown institution, category, status and tab values are dropped: the list is the unfiltered one
        var garbage = await admin.GetAsync("/Admin/Incidents?institutionId=999999&categoryId=999999&status=Nope&tab=zzz&page=-4");
        Assert.Equal(HttpStatusCode.OK, garbage.StatusCode);
        var text = await AdminHttp.TextAsync(garbage);
        Assert.DoesNotContain("Filtreleri temizle", text);
        Assert.Contains("kayıttan 1–", text);
    }

    [Fact]
    public async Task The_list_is_paged_by_twenty_and_a_filter_with_no_match_shows_the_empty_state()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var empty = await scope.AddInstitutionAsync("Empty");
        for (var i = 0; i < 25; i++) await scope.AddIncidentAsync(a.Id, suffix: $"Many{i}");
        using var admin = await AdminHttp.AdminAsync(factory);

        Assert.Contains("25 kayıttan 1–20 arası gösteriliyor", await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={a.Id}")));
        var second = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={a.Id}&page=2"));
        Assert.Contains("25 kayıttan 21–25 arası gösteriliyor", second);
        Assert.Contains($"institutionId={a.Id}", second); // the filter stays in the page links... (here: the previous-page link)

        var none = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={empty.Id}"));
        Assert.Contains("Kayıt bulunamadı", none);
    }

    [Fact]
    public async Task Private_incidents_are_marked_in_the_list()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddIncidentAsync(a.Id, suffix: "Hidden", isPublic: false);
        using var admin = await AdminHttp.AdminAsync(factory);

        var rows = TableOf(await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents?institutionId={a.Id}")));

        Assert.Contains("bi-lock-fill", rows);
    }

    // ---------------- Map ----------------

    [Fact]
    public async Task The_map_page_and_its_json_follow_the_filters()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var inA = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, suffix: "PinA", latitude: 38.61, longitude: 27.43);
        var queued = await scope.AddIncidentAsync(null, suffix: "PinQueue", latitude: 38.66, longitude: 27.31);
        using var admin = await AdminHttp.AdminAsync(factory);

        var page = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents/Map?institutionId={a.Id}"));
        Assert.Contains("data-incident-map", page);
        Assert.Contains($"/Admin/Incidents/MapData?institutionId={a.Id}", page);
        Assert.Contains("lib/leaflet/leaflet.js", page);

        using var ofA = JsonDocument.Parse(await admin.GetStringAsync($"/Admin/Incidents/MapData?institutionId={a.Id}"));
        var pin = Assert.Single(ofA.RootElement.EnumerateArray());
        Assert.Equal(inA.Id, pin.GetProperty("id").GetInt32());
        Assert.Equal(38.61, pin.GetProperty("lat").GetDouble());
        Assert.Equal("InProgress", pin.GetProperty("status").GetString());
        Assert.Equal($"/Admin/Incidents/Details/{inA.Id}", pin.GetProperty("url").GetString());

        using var queue = JsonDocument.Parse(await admin.GetStringAsync("/Admin/Incidents/MapData?tab=unassigned"));
        Assert.Contains(queue.RootElement.EnumerateArray(), p => p.GetProperty("id").GetInt32() == queued.Id);
        Assert.DoesNotContain(queue.RootElement.EnumerateArray(), p => p.GetProperty("id").GetInt32() == inA.Id);
    }

    // ---------------- Details ----------------

    [Fact]
    public async Task The_details_of_an_unassigned_incident_open_on_the_assign_tab_and_hide_the_private_messages()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(a.Id, "staff");
        var queued = await scope.AddIncidentAsync(null, suffix: "Queued");
        var assigned = await scope.AddIncidentAsync(a.Id, suffix: "Assigned");
        await factory.WithDbAsync(async db =>
        {
            db.Messages.Add(new Message { IncidentId = assigned.Id, SenderId = staff.Id, IsFromInstitution = true, Body = "Very private words" });
            await db.SaveChangesAsync();
        });
        using var admin = await AdminHttp.AdminAsync(factory);

        var queuedPage = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents/Details/{queued.Id}"));
        Assert.Contains("Atanmamış", queuedPage);
        Assert.Contains("data-tab=\"assign\" class=\"active\"", queuedPage);
        Assert.Contains("Bu sorun için yönlendirme kuralı bulunamadı", queuedPage);
        Assert.Contains("data-detail-map", queuedPage);
        Assert.DoesNotContain("Bu sorunda vatandaş ile kurum arasında", queuedPage);

        var assignedPage = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents/Details/{assigned.Id}"));
        Assert.Contains(a.Name, assignedPage);
        Assert.Contains("data-tab=\"status\" class=\"active\"", assignedPage);
        Assert.Contains("Bu sorunda vatandaş ile kurum arasında 1 özel mesaj var.", assignedPage);
        Assert.DoesNotContain("Very private words", assignedPage); // only the number is shown

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Admin/Incidents/Details/2147483647")).StatusCode);
    }

    [Fact]
    public async Task A_closed_incident_cannot_be_assigned_and_says_why()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var closed = await scope.AddIncidentAsync(a.Id, IncidentStatus.Rejected, suffix: "Closed");
        using var admin = await AdminHttp.AdminAsync(factory);

        var page = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents/Details/{closed.Id}?tab=assign"));

        Assert.Contains("Kapalı bir sorun kuruma atanamaz", page);
        Assert.DoesNotContain("data-assign-form", page);
    }

    [Fact]
    public async Task The_comments_are_listed_with_a_delete_button_that_deletes_only_that_comment()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Talked");
        var other = await scope.AddIncidentAsync(a.Id, suffix: "Other");
        var citizenId = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync());
        var c1 = await scope.AddCommentAsync(incident.Id, citizenId, "First opinion");
        var c2 = await scope.AddCommentAsync(incident.Id, citizenId, "Second opinion");
        using var admin = await AdminHttp.AdminAsync(factory);

        var page = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Incidents/Details/{incident.Id}"));
        Assert.Contains("First opinion", page);
        Assert.Contains($"/Admin/Incidents/DeleteComment/{incident.Id}/{c1.Id}", page);

        // a comment id of another incident in the route finds nothing
        var wrong = await HttpHelpers.PostFormAsync(admin, $"/Admin/Incidents/Details/{other.Id}", $"/Admin/Incidents/DeleteComment/{other.Id}/{c1.Id}", new());
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);
        Assert.Equal(2, (await LoadAsync(incident.Id)).Comments.Count);

        var response = await HttpHelpers.PostFormAsync(admin, $"/Admin/Incidents/Details/{incident.Id}", $"/Admin/Incidents/DeleteComment/{incident.Id}/{c1.Id}", new());
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var after = await AdminHttp.TextAsync(await admin.GetAsync(HttpHelpers.RedirectPath(response)!));
        Assert.Contains("Yorum silindi.", after);
        Assert.DoesNotContain("First opinion", after);
        Assert.Contains("Second opinion", after);
        Assert.Equal(c2.Id, Assert.Single((await LoadAsync(incident.Id)).Comments).Id);
    }

    // ---------------- Forms ----------------

    [Fact]
    public async Task Assigning_from_the_page_needs_an_institution_and_then_the_incident_lands_in_that_institutions_list()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        await scope.AddInstitutionUserAsync(a.Id, "staff");
        var queued = await scope.AddIncidentAsync(null, suffix: "Waiting");
        using var admin = await AdminHttp.AdminAsync(factory);
        var details = $"/Admin/Incidents/Details/{queued.Id}";

        // nothing chosen: the page comes back with the message and the typed note
        var missing = await HttpHelpers.PostFormAsync(admin, details, $"/Admin/Incidents/Assign/{queued.Id}", new() { ["assignForm.Note"] = "typed note" });
        var missingHtml = await AdminHttp.TextAsync(missing);
        Assert.Equal(HttpStatusCode.OK, missing.StatusCode);
        Assert.Contains("Bu alan zorunludur.", missingHtml);
        Assert.Contains("typed note", missingHtml);
        Assert.Null((await LoadAsync(queued.Id)).InstitutionId);

        // an institution id that does not exist is refused too
        var bogus = await HttpHelpers.PostFormAsync(admin, details, $"/Admin/Incidents/Assign/{queued.Id}", new() { ["assignForm.InstitutionId"] = "2147483647" });
        Assert.Equal(HttpStatusCode.OK, bogus.StatusCode);
        Assert.Null((await LoadAsync(queued.Id)).InstitutionId);

        var ok = await HttpHelpers.PostFormAsync(admin, details, $"/Admin/Incidents/Assign/{queued.Id}",
            new() { ["assignForm.InstitutionId"] = AdminHttp.Id(a.Id), ["assignForm.Note"] = "Yours" });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal(details + "?tab=status", HttpHelpers.RedirectPath(ok));
        var after = await AdminHttp.TextAsync(await admin.GetAsync(HttpHelpers.RedirectPath(ok)!));
        Assert.Contains($"Sorun “{a.Name}” kurumuna atandı.", after);
        Assert.Equal(a.Id, (await LoadAsync(queued.Id)).InstitutionId);

        // the institution sees it now, and it left the queue
        using var staff = await HttpHelpers.SignedInClientAsync(factory, scope.Email("staff"), AdminTestScope.UserPassword);
        Assert.Contains(scope.Name("Waiting"), await AdminHttp.TextAsync(await staff.GetAsync("/Institution/Incidents")));
        var queue = TableOf(await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents?tab=unassigned&sort=newest")));
        Assert.DoesNotContain(scope.Name("Waiting"), queue);
    }

    [Fact]
    public async Task A_rejection_from_the_page_needs_a_note_and_the_same_status_is_refused()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, suffix: "Status");
        using var admin = await AdminHttp.AdminAsync(factory);
        var details = $"/Admin/Incidents/Details/{incident.Id}";
        var post = $"/Admin/Incidents/UpdateStatus/{incident.Id}";

        var noNote = await HttpHelpers.PostFormAsync(admin, details, post, new() { ["statusForm.Status"] = "Rejected" });
        Assert.Contains("Bu işlem için not zorunludur.", await AdminHttp.TextAsync(noNote));

        var same = await HttpHelpers.PostFormAsync(admin, details, post, new() { ["statusForm.Status"] = "InProgress" });
        Assert.Contains("Sorun zaten bu durumda.", await AdminHttp.TextAsync(same));

        var none = await HttpHelpers.PostFormAsync(admin, details, post, new());
        Assert.Contains("Bu alan zorunludur.", await AdminHttp.TextAsync(none));

        Assert.Equal(IncidentStatus.InProgress, (await LoadAsync(incident.Id)).Status);
        Assert.Empty((await LoadAsync(incident.Id)).History);

        var ok = await HttpHelpers.PostFormAsync(admin, details, post, new() { ["statusForm.Status"] = "Rejected", ["statusForm.Note"] = "Duplicate report" });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        var after = await AdminHttp.TextAsync(await admin.GetAsync(HttpHelpers.RedirectPath(ok)!));
        Assert.Contains("Durum güncellendi: Reddedildi", after);
        Assert.Contains("Duplicate report", after); // the note is in the timeline
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.Rejected, saved.Status);
        Assert.Single(saved.History);
    }

    [Fact]
    public async Task The_visibility_switch_and_the_delete_button_work_from_the_page()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(a.Id, suffix: "Doomed");
        using var admin = await AdminHttp.AdminAsync(factory);
        var details = $"/Admin/Incidents/Details/{incident.Id}";

        var hide = await HttpHelpers.PostFormAsync(admin, details, $"/Admin/Incidents/SetVisibility/{incident.Id}", new() { ["isPublic"] = "false" });
        Assert.Equal(HttpStatusCode.Redirect, hide.StatusCode);
        Assert.Contains("Görünürlük güncellendi.", await AdminHttp.TextAsync(await admin.GetAsync(HttpHelpers.RedirectPath(hide)!)));
        Assert.False((await LoadAsync(incident.Id)).IsPublic);

        var delete = await HttpHelpers.PostFormAsync(admin, details, $"/Admin/Incidents/Delete/{incident.Id}", new());
        Assert.Equal(HttpStatusCode.Redirect, delete.StatusCode);
        Assert.Equal("/Admin/Incidents", HttpHelpers.RedirectPath(delete));
        Assert.Contains("Sorun silindi.", await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Incidents")));
        Assert.False(await ExistsAsync(incident.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(details)).StatusCode);
    }

    // ---------------- Notification texts ----------------

    [Fact]
    public async Task The_notifications_of_an_assignment_read_correctly_for_the_citizen_the_staff_and_the_admin()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(a.Id, "staff");
        var queued = await scope.AddIncidentAsync(null, suffix: "Wait");
        var adminId = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.AdminEmail).Select(u => u.Id).SingleAsync());
        await factory.WithDbAsync(async db =>
        {
            // what the report flow (M1) creates for the admins when no institution was found
            db.Notifications.Add(new Notification { UserId = adminId, IncidentId = queued.Id, Type = NotificationType.IncidentAssigned });
            await db.SaveChangesAsync();
        });
        using var admin = await AdminHttp.AdminAsync(factory);
        Assert.Contains($"Kuruma atanamayan yeni sorun: Çöp ve Atık #{queued.Id}", await AdminHttp.TextAsync(await admin.GetAsync("/Notifications")));

        var assign = await HttpHelpers.PostFormAsync(admin, $"/Admin/Incidents/Details/{queued.Id}", $"/Admin/Incidents/Assign/{queued.Id}",
            new() { ["assignForm.InstitutionId"] = AdminHttp.Id(a.Id) });
        Assert.Equal(HttpStatusCode.Redirect, assign.StatusCode);

        // the admin's old "could not be assigned" line now says it was assigned
        var adminText = await AdminHttp.TextAsync(await admin.GetAsync("/Notifications"));
        Assert.Contains($"Bir sorun kuruma atandı: Çöp ve Atık #{queued.Id}", adminText);
        Assert.DoesNotContain($"Kuruma atanamayan yeni sorun: Çöp ve Atık #{queued.Id}", adminText);

        using var staffClient = await HttpHelpers.SignedInClientAsync(factory, staff.Email!, AdminTestScope.UserPassword);
        Assert.Contains($"Kurumunuza yeni bir talep atandı: Çöp ve Atık #{queued.Id}", await AdminHttp.TextAsync(await staffClient.GetAsync("/Notifications")));

        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var citizenText = await AdminHttp.TextAsync(await citizen.GetAsync("/Notifications"));
        Assert.Contains($"#{queued.Id} numaralı sorununuz sorumlu kuruma atandı.", citizenText);
        Assert.DoesNotContain("Kurumunuza yeni bir talep atandı", citizenText);
    }
}
