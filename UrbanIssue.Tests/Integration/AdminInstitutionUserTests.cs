using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E1: institution users (create with a temporary password, edit, reset password, activate / deactivate).</summary>
[Collection(IntegrationCollection.Name)]
public class AdminInstitutionUserTests(AppFactory factory)
{
    private const string NewPassword = "Yeni-sifre1";

    private async Task<T> WithServiceAsync<T>(Func<InstitutionUserAdminService, UserManager<ApplicationUser>, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<InstitutionUserAdminService>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
    }

    private Task<ApplicationUser> ReloadAsync(string id) => factory.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == id));

    private static async Task AssertSessionEndedAsync(HttpClient client)
    {
        var response = await client.GetAsync("/Institution");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(response));
    }

    // ---------------- Create ----------------

    [Fact]
    public async Task A_created_user_is_an_institution_user_who_can_sign_in_and_sees_only_that_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();

        var result = await WithServiceAsync((s, _) => s.CreateAsync("  Ayşe Test ", scope.Email("ayse"), institution.Id, "Gecici-pass1"));

        Assert.True(result.Succeeded);
        var user = await ReloadAsync(result.UserId!);
        Assert.Equal("Ayşe Test", user.FullName);
        Assert.Equal(institution.Id, user.InstitutionId);
        Assert.True(user.IsActive);
        Assert.True(user.EmailConfirmed);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.Contains(AppRoles.InstitutionUser, await WithServiceAsync((_, users) => users.GetRolesAsync(user)));

        using var client = await HttpHelpers.SignedInClientAsync(factory, scope.Email("ayse"), "Gecici-pass1");
        var panel = await AdminHttp.TextAsync(await client.GetAsync("/Institution"));
        Assert.Contains(institution.Name, panel);
        var admin = await client.GetAsync("/Admin");
        Assert.StartsWith("/Account/AccessDenied", HttpHelpers.RedirectPath(admin));
    }

    [Fact]
    public async Task Creating_a_user_with_a_taken_email_or_a_weak_password_fails_and_creates_nobody()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        await scope.AddInstitutionUserAsync(institution.Id, "taken");

        var duplicate = await WithServiceAsync((s, _) => s.CreateAsync("Kopya", scope.Email("taken").ToUpperInvariant(), institution.Id, "Gecici-pass1"));
        Assert.Equal(UserSaveStatus.Failed, duplicate.Status);
        Assert.Contains(duplicate.Errors, e => e.Code is "DuplicateEmail" or "DuplicateUserName");

        foreach (var (password, code) in new[] { ("kisa1", "PasswordTooShort"), ("sadeceharfler", "PasswordRequiresDigit"), ("1234567890", "PasswordRequiresLetter") })
        {
            var weak = await WithServiceAsync((s, _) => s.CreateAsync("Zayıf", scope.Email("weak"), institution.Id, password));
            Assert.Equal(UserSaveStatus.Failed, weak.Status);
            Assert.Contains(weak.Errors, e => e.Code == code);
        }
        Assert.Null(await WithServiceAsync((_, users) => users.FindByEmailAsync(scope.Email("weak"))));
    }

    [Fact]
    public async Task A_user_cannot_be_created_for_an_inactive_or_unknown_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inactive = await scope.AddInstitutionAsync("Inactive", active: false);

        var forInactive = await WithServiceAsync((s, _) => s.CreateAsync("Kimse", scope.Email("a"), inactive.Id, "Gecici-pass1"));
        var forUnknown = await WithServiceAsync((s, _) => s.CreateAsync("Kimse", scope.Email("b"), int.MaxValue, "Gecici-pass1"));

        Assert.Equal(UserSaveStatus.InstitutionInvalid, forInactive.Status);
        Assert.Equal(UserSaveStatus.InstitutionInvalid, forUnknown.Status);
        Assert.Null(await WithServiceAsync((_, users) => users.FindByEmailAsync(scope.Email("a"))));
    }

    // ---------------- Edit ----------------

    [Fact]
    public async Task Editing_changes_the_name_and_keeps_open_sessions_when_the_institution_is_the_same()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var user = await scope.AddInstitutionUserAsync(institution.Id);
        using var client = await HttpHelpers.SignedInClientAsync(factory, user.Email!, AdminTestScope.UserPassword);

        var result = await WithServiceAsync((s, _) => s.UpdateAsync(user.Id, "  Yeni Ad  ", institution.Id));

        Assert.True(result.Succeeded);
        Assert.Equal("Yeni Ad", (await ReloadAsync(user.Id)).FullName);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Institution")).StatusCode);
    }

    [Fact]
    public async Task Moving_a_user_to_another_institution_ends_the_open_sessions()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var first = await scope.AddInstitutionAsync("First");
        var second = await scope.AddInstitutionAsync("Second");
        var user = await scope.AddInstitutionUserAsync(first.Id);
        using var client = await HttpHelpers.SignedInClientAsync(factory, user.Email!, AdminTestScope.UserPassword);
        Assert.Contains(first.Name, await AdminHttp.TextAsync(await client.GetAsync("/Institution")));

        var result = await WithServiceAsync((s, _) => s.UpdateAsync(user.Id, user.FullName, second.Id));

        Assert.True(result.Succeeded);
        Assert.Equal(second.Id, (await ReloadAsync(user.Id)).InstitutionId);
        await AssertSessionEndedAsync(client); // the old session carried the old institution as a claim

        using var again = await HttpHelpers.SignedInClientAsync(factory, user.Email!, AdminTestScope.UserPassword);
        Assert.Contains(second.Name, await AdminHttp.TextAsync(await again.GetAsync("/Institution")));
    }

    [Fact]
    public async Task A_user_cannot_be_moved_to_an_inactive_institution_but_may_stay_in_one()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var active = await scope.AddInstitutionAsync("Active");
        var inactive = await scope.AddInstitutionAsync("Inactive", active: false);
        var user = await scope.AddInstitutionUserAsync(active.Id);

        var refused = await WithServiceAsync((s, _) => s.UpdateAsync(user.Id, "Ad", inactive.Id));
        Assert.Equal(UserSaveStatus.InstitutionInvalid, refused.Status);
        Assert.Equal(active.Id, (await ReloadAsync(user.Id)).InstitutionId);

        // The user's own institution becomes inactive later: renaming the user must still work
        await factory.WithDbAsync(db => db.Institutions.Where(i => i.Id == active.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, false)));
        var stays = await WithServiceAsync((s, _) => s.UpdateAsync(user.Id, "Başka Ad", active.Id));
        Assert.True(stays.Succeeded);
    }

    [Fact]
    public async Task Only_institution_users_can_be_changed_never_citizens_or_admins()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var (citizenId, adminId) = await factory.WithDbAsync(async db =>
            (await db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync(),
             await db.Users.Where(u => u.Email == AppFactory.AdminEmail).Select(u => u.Id).SingleAsync()));

        foreach (var id in new[] { citizenId, adminId, "no-such-user" })
        {
            Assert.Equal(UserSaveStatus.NotFound, (await WithServiceAsync((s, _) => s.UpdateAsync(id, "Hacked", institution.Id))).Status);
            Assert.Equal(UserSaveStatus.NotFound, (await WithServiceAsync((s, _) => s.ResetPasswordAsync(id, NewPassword))).Status);
            Assert.Equal(UserSaveStatus.NotFound, (await WithServiceAsync((s, _) => s.SetActiveAsync(id, false))).Status);
        }

        Assert.True((await ReloadAsync(citizenId)).IsActive);
        Assert.NotEqual("Hacked", (await ReloadAsync(citizenId)).FullName);

        using var client = await AdminHttp.AdminAsync(factory);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Admin/InstitutionUsers/Edit/{citizenId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Admin/InstitutionUsers/ResetPassword/{adminId}")).StatusCode);
    }

    // ---------------- Reset password ----------------

    [Fact]
    public async Task A_rejected_new_password_changes_nothing()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var user = await scope.AddInstitutionUserAsync(institution.Id);
        var hashBefore = (await ReloadAsync(user.Id)).PasswordHash;
        var stampBefore = (await ReloadAsync(user.Id)).SecurityStamp;

        var result = await WithServiceAsync((s, _) => s.ResetPasswordAsync(user.Id, "kisa"));

        Assert.Equal(UserSaveStatus.Failed, result.Status);
        Assert.NotEmpty(result.Errors);
        Assert.Equal(hashBefore, (await ReloadAsync(user.Id)).PasswordHash);
        Assert.Equal(stampBefore, (await ReloadAsync(user.Id)).SecurityStamp);
    }

    [Fact]
    public async Task Resetting_the_password_sets_the_new_one_ends_open_sessions_and_clears_a_lockout()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var user = await scope.AddInstitutionUserAsync(institution.Id);
        using var openSession = await HttpHelpers.SignedInClientAsync(factory, user.Email!, AdminTestScope.UserPassword);

        // Five wrong attempts lock the account
        for (var i = 0; i < 5; i++)
        {
            using var attacker = factory.CreateBrowser();
            Assert.Equal(HttpStatusCode.OK, (await HttpHelpers.LoginAsync(attacker, user.Email!, "Wrong-pass9")).StatusCode);
        }
        using (var locked = factory.CreateBrowser())
        {
            var blocked = await HttpHelpers.LoginAsync(locked, user.Email!, AdminTestScope.UserPassword);
            Assert.Equal(HttpStatusCode.OK, blocked.StatusCode); // locked even with the right password
        }
        Assert.NotNull((await ReloadAsync(user.Id)).LockoutEnd);

        var result = await WithServiceAsync((s, _) => s.ResetPasswordAsync(user.Id, NewPassword));

        Assert.True(result.Succeeded);
        var after = await ReloadAsync(user.Id);
        Assert.Null(after.LockoutEnd);
        Assert.Equal(0, after.AccessFailedCount);
        await AssertSessionEndedAsync(openSession);

        using var oldPassword = factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.OK, (await HttpHelpers.LoginAsync(oldPassword, user.Email!, AdminTestScope.UserPassword)).StatusCode);
        using var newPassword = factory.CreateBrowser();
        var login = await HttpHelpers.LoginAsync(newPassword, user.Email!, NewPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/Institution", HttpHelpers.RedirectPath(login));
    }

    // ---------------- Activate / deactivate ----------------

    [Fact]
    public async Task Deactivating_a_user_ends_open_sessions_and_blocks_sign_in_until_it_is_activated_again()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        var user = await scope.AddInstitutionUserAsync(institution.Id);
        using var openSession = await HttpHelpers.SignedInClientAsync(factory, user.Email!, AdminTestScope.UserPassword);
        Assert.Equal(HttpStatusCode.OK, (await openSession.GetAsync("/Institution")).StatusCode);
        var stampBefore = (await ReloadAsync(user.Id)).SecurityStamp;

        Assert.True((await WithServiceAsync((s, _) => s.SetActiveAsync(user.Id, false))).Succeeded);

        var inactive = await ReloadAsync(user.Id);
        Assert.False(inactive.IsActive);
        Assert.NotEqual(stampBefore, inactive.SecurityStamp);
        await AssertSessionEndedAsync(openSession);
        using (var blocked = factory.CreateBrowser())
        {
            Assert.Equal(HttpStatusCode.OK, (await HttpHelpers.LoginAsync(blocked, user.Email!, AdminTestScope.UserPassword)).StatusCode);
        }

        Assert.True((await WithServiceAsync((s, _) => s.SetActiveAsync(user.Id, true))).Succeeded);
        using var again = factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.Redirect, (await HttpHelpers.LoginAsync(again, user.Email!, AdminTestScope.UserPassword)).StatusCode);
    }

    // ---------------- Pages ----------------

    [Fact]
    public async Task An_admin_creates_edits_resets_and_deactivates_a_user_in_the_browser_flow()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        using var client = await AdminHttp.AdminAsync(factory);

        // The institution page links to the form with the institution preselected and a way back
        var details = await AdminHttp.TextAsync(await client.GetAsync($"/Admin/Institutions/Details/{institution.Id}"));
        Assert.Contains($"/Admin/InstitutionUsers/Create?institutionId={institution.Id}", details);

        var create = await HttpHelpers.PostFormAsync(client, "/Admin/InstitutionUsers/Create", "/Admin/InstitutionUsers/Create",
            new Dictionary<string, string>
            {
                ["FullName"] = "Mehmet Deneme", ["Email"] = scope.Email("mehmet"), ["InstitutionId"] = AdminHttp.Id(institution.Id),
                ["TemporaryPassword"] = "Gecici-pass1", ["ReturnUrl"] = $"/Admin/Institutions/Details/{institution.Id}"
            });
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        Assert.Equal($"/Admin/Institutions/Details/{institution.Id}", HttpHelpers.RedirectPath(create));
        var user = await factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Email == scope.Email("mehmet")));

        var list = await AdminHttp.TextAsync(await client.GetAsync("/Admin/InstitutionUsers?page=99"));
        Assert.Contains("kayıttan", list);

        var edit = await HttpHelpers.PostFormAsync(client, $"/Admin/InstitutionUsers/Edit/{user.Id}", $"/Admin/InstitutionUsers/Edit/{user.Id}",
            new Dictionary<string, string> { ["FullName"] = "Mehmet Değişti", ["InstitutionId"] = AdminHttp.Id(institution.Id), ["Email"] = "forged@example.com" });
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        var edited = await ReloadAsync(user.Id);
        Assert.Equal("Mehmet Değişti", edited.FullName);
        Assert.Equal(scope.Email("mehmet"), edited.Email); // the e-mail is the login and cannot be changed

        var reset = await HttpHelpers.PostFormAsync(client, $"/Admin/InstitutionUsers/ResetPassword/{user.Id}", $"/Admin/InstitutionUsers/ResetPassword/{user.Id}",
            new Dictionary<string, string> { ["NewPassword"] = NewPassword });
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        using (var signIn = factory.CreateBrowser())
            Assert.Equal(HttpStatusCode.Redirect, (await HttpHelpers.LoginAsync(signIn, scope.Email("mehmet"), NewPassword)).StatusCode);

        var toggle = await HttpHelpers.PostFormAsync(client, "/Admin/InstitutionUsers", $"/Admin/InstitutionUsers/Toggle/{user.Id}",
            new Dictionary<string, string> { ["active"] = "false", ["returnUrl"] = "/Admin/InstitutionUsers" });
        Assert.Equal("/Admin/InstitutionUsers", HttpHelpers.RedirectPath(toggle));
        Assert.False((await ReloadAsync(user.Id)).IsActive);
    }

    [Fact]
    public async Task The_user_forms_show_field_errors()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync();
        await scope.AddInstitutionUserAsync(institution.Id, "exists");
        using var client = await AdminHttp.AdminAsync(factory);
        var before = await factory.WithDbAsync(db => db.Users.CountAsync());

        async Task<string> Create(Dictionary<string, string> fields)
        {
            var response = await HttpHelpers.PostFormAsync(client, "/Admin/InstitutionUsers/Create", "/Admin/InstitutionUsers/Create", fields);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await AdminHttp.TextAsync(response);
        }

        var empty = await Create(new() { ["FullName"] = "", ["Email"] = "", ["InstitutionId"] = "", ["TemporaryPassword"] = "" });
        Assert.Equal(4, CountOf(empty, "field-validation-error")); // one error under each of the four fields

        var badEmail = await Create(new() { ["FullName"] = "Ad", ["Email"] = "nope", ["InstitutionId"] = AdminHttp.Id(institution.Id), ["TemporaryPassword"] = "Gecici-pass1" });
        Assert.Contains("Geçerli bir e-posta adresi girin.", badEmail);

        var taken = await Create(new() { ["FullName"] = "Ad", ["Email"] = scope.Email("exists"), ["InstitutionId"] = AdminHttp.Id(institution.Id), ["TemporaryPassword"] = "Gecici-pass1" });
        Assert.Contains("Bu e-posta adresi zaten kayıtlı.", taken);

        var weak = await Create(new() { ["FullName"] = "Ad", ["Email"] = scope.Email("new"), ["InstitutionId"] = AdminHttp.Id(institution.Id), ["TemporaryPassword"] = "sadeceharfler" });
        Assert.Contains("Şifre en az bir rakam içermelidir.", weak);
        Assert.Contains(scope.Email("new"), weak); // typed values stay

        Assert.Equal(before, await factory.WithDbAsync(db => db.Users.CountAsync()));

        var user = await factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Email == scope.Email("exists")));
        var resetWeak = await HttpHelpers.PostFormAsync(client, $"/Admin/InstitutionUsers/ResetPassword/{user.Id}", $"/Admin/InstitutionUsers/ResetPassword/{user.Id}",
            new Dictionary<string, string> { ["NewPassword"] = "kisa1" });
        Assert.Equal(HttpStatusCode.OK, resetWeak.StatusCode);
        Assert.Contains("Şifre en az 8 karakter olmalıdır.", await AdminHttp.TextAsync(resetWeak));
    }

    private static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var index = text.IndexOf(needle, StringComparison.Ordinal); index >= 0; index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal)) count++;
        return count;
    }
}
