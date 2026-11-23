using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Tests.Integration;

/// <summary>E4: citizen management: list with search, details, reset password, activate / deactivate. Other roles are never reachable here.</summary>
[Collection(IntegrationCollection.Name)]
public class AdminCitizenTests(AppFactory factory)
{
    private static string TableOf(string html)
    {
        var start = html.IndexOf("<tbody>", StringComparison.Ordinal);
        return html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
    }

    private Task<ApplicationUser> UserAsync(string email) => factory.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Email == email));

    // ---------------- List and search ----------------

    [Fact]
    public async Task The_list_has_only_citizens_with_their_incident_counts()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(inst.Id, "staff");
        var citizen = await scope.AddCitizenAsync("reporter", "Zeynep Reporter", phone: "0555 111 22 33");
        await scope.AddIncidentAsync(inst.Id, suffix: "One", citizenId: citizen.Id);
        await scope.AddIncidentAsync(null, suffix: "Two", citizenId: citizen.Id);
        using var admin = await AdminHttp.AdminAsync(factory);

        var html = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens?q=" + scope.Prefix));
        var rows = TableOf(html);

        Assert.Contains("Zeynep Reporter", rows);
        Assert.Contains("0555 111 22 33", rows);
        Assert.Matches(@"data-label=""Bildirim"">2<", rows);
        Assert.DoesNotContain(staff.Email!, rows); // institution users are not citizens
        Assert.DoesNotContain(AppFactory.AdminEmail, rows);

        // the full list has the seeded citizens but neither staff nor admins
        var all = TableOf(await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens")));
        Assert.Contains(AppFactory.CitizenEmail, all);
        Assert.DoesNotContain(AppFactory.AdminEmail, all);
        Assert.DoesNotContain(AppFactory.InstitutionEmail, all);
    }

    [Fact]
    public async Task Search_finds_by_name_or_email_ignoring_case_and_takes_percent_signs_literally()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        await scope.AddCitizenAsync("anna", "Anna Quickfox");
        await scope.AddCitizenAsync("percent", "Pct 100% Done");
        using var admin = await AdminHttp.AdminAsync(factory);

        var byName = TableOf(await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens?q=QUICKFOX")));
        Assert.Contains("Anna Quickfox", byName);
        Assert.DoesNotContain("Pct 100%", byName);

        var byEmail = TableOf(await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Citizens?q={scope.Prefix.ToUpperInvariant()}.ANNA")));
        Assert.Contains("Anna Quickfox", byEmail);

        var percent = TableOf(await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens?q=100%25")));
        Assert.Contains("Pct 100% Done", percent);
        Assert.DoesNotContain("Anna Quickfox", percent);

        // "%" alone is text, not "everything"; "_" is text too
        var lone = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens?q=%25_%25"));
        Assert.Contains("Aramanıza uyan vatandaş yok.", lone);

        var none = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens?q=nobodyhasthisname"));
        Assert.Contains("Aramanıza uyan vatandaş yok.", none);
        Assert.DoesNotContain("Filtreleri temizle", none);   // there is no clear-filters button
    }

    [Fact]
    public async Task The_list_is_paged_by_twenty_and_keeps_the_search_text()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        for (var i = 0; i < 22; i++) await scope.AddCitizenAsync($"c{i:00}", $"Pager Person {i:00}");
        using var admin = await AdminHttp.AdminAsync(factory);

        var first = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Citizens?q={scope.Prefix}"));
        Assert.Contains("22 kayıttan 1–20 arası gösteriliyor", first);
        Assert.Contains($"q={scope.Prefix}", first); // the next-page link keeps the search
        var second = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Citizens?q={scope.Prefix}&page=2"));
        Assert.Contains("22 kayıttan 21–22 arası gösteriliyor", second);
    }

    // ---------------- Details ----------------

    [Fact]
    public async Task The_details_show_the_profile_and_the_reported_incidents()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var citizen = await scope.AddCitizenAsync("detail", "Deniz Detail", phone: "0532 000 00 00");
        var incident = await scope.AddIncidentAsync(inst.Id, suffix: "Mine", citizenId: citizen.Id);
        using var admin = await AdminHttp.AdminAsync(factory);

        var html = await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Citizens/Details/{citizen.Id}"));

        Assert.Contains("Deniz Detail", html);
        Assert.Contains(citizen.Email!, html);
        Assert.Contains("0532 000 00 00", html);
        Assert.Contains("Bildirdiği sorunlar (1)", html);
        Assert.Contains(scope.Name("Mine"), html);
        Assert.Contains($"/Admin/Incidents/Details/{incident.Id}", html);
        Assert.Contains($"/Admin/Citizens/ResetPassword/{citizen.Id}", html);
    }

    [Fact]
    public async Task A_citizen_without_incidents_says_so_and_unknown_or_foreign_ids_are_404()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(inst.Id, "staff");
        var citizen = await scope.AddCitizenAsync("quiet", "Quiet One");
        var adminUser = await UserAsync(AppFactory.AdminEmail);
        using var admin = await AdminHttp.AdminAsync(factory);

        Assert.Contains("Bu vatandaş henüz sorun bildirmedi.", await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/Citizens/Details/{citizen.Id}")));

        foreach (var id in new[] { staff.Id, adminUser.Id, "does-not-exist" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/Admin/Citizens/Details/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/Admin/Citizens/ResetPassword/{id}")).StatusCode);
        }
    }

    // ---------------- Activate / deactivate ----------------

    [Fact]
    public async Task Deactivating_a_citizen_ends_the_session_and_blocks_the_sign_in_until_it_is_reactivated()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var citizen = await scope.AddCitizenAsync("active");
        using var session = await HttpHelpers.SignedInClientAsync(factory, citizen.Email!, AdminTestScope.UserPassword);
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/Profile")).StatusCode);
        using var admin = await AdminHttp.AdminAsync(factory);

        var off = await HttpHelpers.PostFormAsync(admin, "/Admin/Citizens", $"/Admin/Citizens/Toggle/{citizen.Id}", new() { ["active"] = "false", ["returnUrl"] = "/Admin/Citizens" });

        Assert.Equal(HttpStatusCode.Redirect, off.StatusCode);
        Assert.Equal("/Admin/Citizens", HttpHelpers.RedirectPath(off));
        Assert.Contains("Kullanıcı pasif yapıldı", await AdminHttp.TextAsync(await admin.GetAsync("/Admin/Citizens")));
        Assert.False((await UserAsync(citizen.Email!)).IsActive);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(await session.GetAsync("/Profile"))); // the open session ended

        var login = await HttpHelpers.LoginAsync(factory.CreateBrowser(), citizen.Email!, AdminTestScope.UserPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode); // back on the form with an error

        var on = await HttpHelpers.PostFormAsync(admin, $"/Admin/Citizens/Details/{citizen.Id}", $"/Admin/Citizens/Toggle/{citizen.Id}",
            new() { ["active"] = "true", ["returnUrl"] = $"/Admin/Citizens/Details/{citizen.Id}" });
        Assert.Equal($"/Admin/Citizens/Details/{citizen.Id}", HttpHelpers.RedirectPath(on));
        Assert.True((await UserAsync(citizen.Email!)).IsActive);
        using var again = await HttpHelpers.SignedInClientAsync(factory, citizen.Email!, AdminTestScope.UserPassword);
        Assert.Equal(HttpStatusCode.OK, (await again.GetAsync("/Profile")).StatusCode);
    }

    [Fact]
    public async Task The_toggle_never_touches_an_institution_user_or_an_admin()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(inst.Id, "staff");
        var adminUser = await UserAsync(AppFactory.AdminEmail);
        using var admin = await AdminHttp.AdminAsync(factory);

        foreach (var id in new[] { staff.Id, adminUser.Id })
        {
            var response = await HttpHelpers.PostFormAsync(admin, "/Admin/Citizens", $"/Admin/Citizens/Toggle/{id}", new() { ["active"] = "false" });
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        Assert.True((await UserAsync(staff.Email!)).IsActive);
        Assert.True((await UserAsync(AppFactory.AdminEmail)).IsActive);
    }

    // ---------------- Reset password ----------------

    [Fact]
    public async Task Resetting_the_password_ends_the_session_and_the_new_password_works()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var citizen = await scope.AddCitizenAsync("reset");
        using var session = await HttpHelpers.SignedInClientAsync(factory, citizen.Email!, AdminTestScope.UserPassword);
        using var admin = await AdminHttp.AdminAsync(factory);
        var page = $"/Admin/Citizens/ResetPassword/{citizen.Id}";

        var weak = await HttpHelpers.PostFormAsync(admin, page, page, new() { ["NewPassword"] = "abc" });
        Assert.Equal(HttpStatusCode.OK, weak.StatusCode);
        Assert.Contains("field-validation-error", await AdminHttp.TextAsync(weak));
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/Profile")).StatusCode); // a rejected password changes nothing

        var empty = await HttpHelpers.PostFormAsync(admin, page, page, new() { ["NewPassword"] = "" });
        Assert.Contains("Bu alan zorunludur.", await AdminHttp.TextAsync(empty));

        var ok = await HttpHelpers.PostFormAsync(admin, page, page, new() { ["NewPassword"] = "Brand-new1" });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal($"/Admin/Citizens/Details/{citizen.Id}", HttpHelpers.RedirectPath(ok));
        Assert.Contains("Şifre sıfırlandı.", await AdminHttp.TextAsync(await admin.GetAsync(HttpHelpers.RedirectPath(ok)!)));

        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(await session.GetAsync("/Profile")));
        Assert.Equal(HttpStatusCode.OK, (await HttpHelpers.LoginAsync(factory.CreateBrowser(), citizen.Email!, AdminTestScope.UserPassword)).StatusCode); // old one fails
        using var fresh = await HttpHelpers.SignedInClientAsync(factory, citizen.Email!, "Brand-new1");
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/Profile")).StatusCode);
    }

    [Fact]
    public async Task Resetting_the_password_of_an_institution_user_or_admin_through_the_citizen_page_is_a_404()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(inst.Id, "staff");
        using var admin = await AdminHttp.AdminAsync(factory);
        var citizen = await scope.AddCitizenAsync("other");

        // a token from a real page, then a post for an id that is not a citizen
        var response = await HttpHelpers.PostFormAsync(admin, $"/Admin/Citizens/ResetPassword/{citizen.Id}", $"/Admin/Citizens/ResetPassword/{staff.Id}",
            new() { ["NewPassword"] = "Brand-new1" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var still = await HttpHelpers.SignedInClientAsync(factory, staff.Email!, AdminTestScope.UserPassword); // old password still valid
        Assert.Equal(HttpStatusCode.OK, (await still.GetAsync("/Institution")).StatusCode);
    }
}
