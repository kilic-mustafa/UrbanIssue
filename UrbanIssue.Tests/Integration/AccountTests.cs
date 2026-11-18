using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class AccountTests(AppFactory factory)
{
    private const string GoodPassword = "Pass1234a";

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private static Dictionary<string, string> RegisterForm(string email, string password = GoodPassword, bool kvkk = true) => new()
    {
        ["FullName"] = "Test Kullanıcı",
        ["Email"] = email,
        ["Password"] = password,
        ["ConfirmPassword"] = password,
        ["AcceptKvkk"] = kvkk ? "true" : "false"
    };

    private async Task<ApplicationUser?> FindUserAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
    }

    private async Task<IList<string>> RolesOfAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await manager.GetRolesAsync((await manager.FindByEmailAsync(email))!);
    }

    [Fact]
    public async Task A_visitor_can_register_as_a_citizen_and_is_signed_in()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();

        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Incidents/Create", HttpHelpers.RedirectPath(response));

        var user = await FindUserAsync(email);
        Assert.NotNull(user);
        Assert.Equal(["Citizen"], await RolesOfAsync(email));
        Assert.Null(user.InstitutionId);
        Assert.True(user.IsActive);
        Assert.Equal("Test Kullanıcı", user.FullName);

        // already signed in: the citizen pages open
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Incidents")).StatusCode);
    }

    [Fact]
    public async Task Registration_ignores_role_institution_and_active_values_sent_by_the_client()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        var form = RegisterForm(email);
        form["Role"] = "SuperAdmin";
        form["InstitutionId"] = "1";
        form["IsActive"] = "false";
        form["PreferredLanguage"] = "de";

        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var user = (await FindUserAsync(email))!;
        Assert.Equal(["Citizen"], await RolesOfAsync(email));
        Assert.Null(user.InstitutionId);
        Assert.True(user.IsActive);
        Assert.Contains(user.PreferredLanguage, new[] { "tr", "en" });

        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Admin")).StatusCode); // access denied, not the panel
    }

    [Fact]
    public async Task Registration_requires_the_privacy_consent()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();

        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email, kvkk: false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("aydınlatma metnini onaylayın", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync(email));
    }

    [Theory]
    [InlineData("short1a")]       // fewer than 8 characters
    [InlineData("onlyletters")]   // no digit
    [InlineData("1234567890")]    // no letter
    public async Task Registration_enforces_the_password_policy(string password)
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();

        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email, password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await FindUserAsync(email));
    }

    [Fact]
    public async Task Registering_an_existing_email_shows_a_localized_error()
    {
        using var client = factory.CreateBrowser();

        var response = await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(AppFactory.CitizenEmail));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Bu e-posta adresi zaten kayıtlı.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_wrong_password_gives_a_generic_message()
    {
        using var client = factory.CreateBrowser();

        var wrongPassword = await HttpHelpers.LoginAsync(client, AppFactory.CitizenEmail, "Wrong-pass1");
        var unknownUser = await HttpHelpers.LoginAsync(client, "nobody@example.com", "Wrong-pass1");

        Assert.Equal(HttpStatusCode.OK, wrongPassword.StatusCode);
        Assert.Contains("E-posta veya şifre hatalı.", await wrongPassword.Content.ReadAsStringAsync());
        Assert.Contains("E-posta veya şifre hatalı.", await unknownUser.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Five_wrong_attempts_lock_the_account()
    {
        var email = NewEmail();
        using (var register = factory.CreateBrowser())
        {
            await HttpHelpers.PostFormAsync(register, "/Account/Register", "/Account/Register", RegisterForm(email));
        }

        using var client = factory.CreateBrowser();
        for (var i = 0; i < 5; i++) await HttpHelpers.LoginAsync(client, email, "Wrong-pass1");

        var locked = await HttpHelpers.LoginAsync(client, email, GoodPassword); // even the right password is refused now
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Contains("kilitlendi", await locked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_inactive_user_cannot_sign_in_and_the_message_needs_the_right_password()
    {
        var email = NewEmail();
        using (var register = factory.CreateBrowser())
        {
            await HttpHelpers.PostFormAsync(register, "/Account/Register", "/Account/Register", RegisterForm(email));
        }
        await Deactivate(email);

        using var client = factory.CreateBrowser();
        var wrong = await HttpHelpers.LoginAsync(client, email, "Wrong-pass1");
        Assert.Contains("E-posta veya şifre hatalı.", await wrong.Content.ReadAsStringAsync());

        var right = await HttpHelpers.LoginAsync(client, email, GoodPassword);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.Contains("pasif", await right.Content.ReadAsStringAsync());
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(await client.GetAsync("/Profile")));
    }

    [Fact]
    public async Task Deactivating_a_user_ends_the_open_session()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Profile")).StatusCode);

        await Deactivate(email);

        var response = await client.GetAsync("/Profile");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", HttpHelpers.RedirectPath(response));
    }

    [Fact]
    public async Task Claims_carry_the_institution_of_an_institution_user()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var factoryOfPrincipals = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();

        var clerk = (await users.FindByEmailAsync(AppFactory.InstitutionEmail))!;
        var principal = await factoryOfPrincipals.CreateAsync(clerk);
        Assert.Equal(clerk.InstitutionId, UrbanIssue.Web.Helpers.ClaimsPrincipalExtensions.GetInstitutionId(principal));
        Assert.Equal(clerk.FullName, UrbanIssue.Web.Helpers.ClaimsPrincipalExtensions.GetFullName(principal));
        Assert.True(principal.IsInRole(AppRoles.InstitutionUser));

        var citizen = (await users.FindByEmailAsync(AppFactory.CitizenEmail))!;
        Assert.Null(UrbanIssue.Web.Helpers.ClaimsPrincipalExtensions.GetInstitutionId(await factoryOfPrincipals.CreateAsync(citizen)));
    }

    [Fact]
    public async Task Profile_changes_name_phone_and_language()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));

        var response = await HttpHelpers.PostFormAsync(client, "/Profile", "/Profile", new Dictionary<string, string>
        {
            ["FullName"] = "Yeni İsim", ["PhoneNumber"] = "0532 000 11 22", ["Language"] = "en"
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var user = (await FindUserAsync(email))!;
        Assert.Equal("Yeni İsim", user.FullName);
        Assert.Equal("0532 000 11 22", user.PhoneNumber);
        Assert.Equal("en", user.PreferredLanguage);
        Assert.Equal(email, user.Email); // the e-mail cannot be changed here
    }

    [Fact]
    public async Task Profile_rejects_an_empty_name_and_an_unsupported_language()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));

        var response = await HttpHelpers.PostFormAsync(client, "/Profile", "/Profile", new Dictionary<string, string>
        {
            ["FullName"] = "", ["PhoneNumber"] = "<script>", ["Language"] = "de"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Test Kullanıcı", (await FindUserAsync(email))!.FullName);

        // the side card keeps showing the saved name, not the empty value that was just posted
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("fw-bold fs-5 mt-3\">Test Kullanıcı<", html);
    }

    [Fact]
    public async Task The_profile_confirmation_is_shown_in_the_language_that_was_just_chosen()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));

        // the culture cookie changes in the same response that sets the toast: the toast must follow it
        await HttpHelpers.PostFormAsync(client, "/Profile", "/Profile", new Dictionary<string, string>
        {
            ["FullName"] = "Test Kullanıcı", ["Language"] = "en"
        });
        var html = await (await client.GetAsync("/Profile")).Content.ReadAsStringAsync();

        Assert.Contains("lang=\"en\"", html);
        Assert.Contains("data-toast=\"Profile updated.\"", html);
    }

    [Fact]
    public async Task The_welcome_message_after_sign_in_uses_the_language_of_the_user()
    {
        var email = NewEmail();
        using (var register = factory.CreateBrowser())
        {
            await HttpHelpers.PostFormAsync(register, "/Account/Register", "/Account/Register", RegisterForm(email));
            await HttpHelpers.PostFormAsync(register, "/Profile", "/Profile", new Dictionary<string, string>
            {
                ["FullName"] = "Test Kullanıcı", ["Language"] = "en"
            });
        }

        using var browser = factory.CreateBrowser(); // no cookie: Turkish until the sign in applies the preference
        await HttpHelpers.LoginAsync(browser, email, GoodPassword);
        var html = await (await browser.GetAsync("/Incidents")).Content.ReadAsStringAsync();

        Assert.Contains("data-toast=\"Welcome, Test!\"", html);
    }

    [Fact]
    public async Task The_report_page_does_not_highlight_my_reports_in_the_top_menu()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));

        static string TopMenu(string html)
        {
            var start = html.IndexOf("class=\"nav-links", StringComparison.Ordinal);
            return html[start..html.IndexOf("</nav>", start, StringComparison.Ordinal)];
        }
        static bool MyReportsActive(string menu)
            => System.Text.RegularExpressions.Regex.IsMatch(menu, "<a[^>]*href=\"/Incidents\"[^>]*class=\"active\"|<a[^>]*class=\"active\"[^>]*href=\"/Incidents\"");

        Assert.False(MyReportsActive(TopMenu(await (await client.GetAsync("/Incidents/Create")).Content.ReadAsStringAsync())));
        Assert.True(MyReportsActive(TopMenu(await (await client.GetAsync("/Incidents")).Content.ReadAsStringAsync())));
    }

    [Fact]
    public async Task The_email_placeholder_on_the_login_page_follows_the_language()
    {
        using var client = factory.CreateBrowser();
        Assert.Contains("placeholder=\"ornek@eposta.com\"", await (await client.GetAsync("/Account/Login")).Content.ReadAsStringAsync());

        await HttpHelpers.PostFormAsync(client, "/", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/" });
        Assert.Contains("placeholder=\"name@example.com\"", await (await client.GetAsync("/Account/Login")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Password_can_be_changed_only_with_the_current_password()
    {
        var email = NewEmail();
        using var client = factory.CreateBrowser();
        await HttpHelpers.PostFormAsync(client, "/Account/Register", "/Account/Register", RegisterForm(email));

        var wrong = await HttpHelpers.PostFormAsync(client, "/Profile/ChangePassword", "/Profile/ChangePassword", new Dictionary<string, string>
        {
            ["CurrentPassword"] = "Not-my-pass1", ["NewPassword"] = "Newpass456b", ["ConfirmPassword"] = "Newpass456b"
        });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Contains("Mevcut şifre hatalı.", await wrong.Content.ReadAsStringAsync());

        var ok = await HttpHelpers.PostFormAsync(client, "/Profile/ChangePassword", "/Profile/ChangePassword", new Dictionary<string, string>
        {
            ["CurrentPassword"] = GoodPassword, ["NewPassword"] = "Newpass456b", ["ConfirmPassword"] = "Newpass456b"
        });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);

        using var other = factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.Redirect, (await HttpHelpers.LoginAsync(other, email, "Newpass456b")).StatusCode);
    }

    [Fact]
    public async Task Panel_users_use_the_same_profile_pages_in_the_panel_layout()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);

        var html = await (await client.GetAsync("/Profile")).Content.ReadAsStringAsync();
        Assert.Contains("layout-panel", html);
        Assert.Contains("Manisa Büyükşehir Belediyesi", html);
    }

    [Fact]
    public async Task The_login_page_shows_the_sample_accounts_in_development_only()
    {
        var html = await (await factory.CreateBrowser().GetAsync("/Account/Login")).Content.ReadAsStringAsync();

        Assert.Contains(AppFactory.CitizenEmail, html);
        Assert.Contains(AppFactory.InstitutionEmail, html);
        Assert.Contains(AppFactory.AdminEmail, html);
        Assert.DoesNotContain(AppFactory.DemoPassword, html); // the password is never sent to the browser
    }

    [Fact]
    public async Task The_quick_login_signs_in_a_sample_account_and_refuses_other_emails()
    {
        using var client = factory.CreateBrowser();
        var ok = await HttpHelpers.PostFormAsync(client, "/Account/Login", "/Account/DevLogin", new Dictionary<string, string> { ["email"] = AppFactory.CitizenEmail });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal("/Incidents", HttpHelpers.RedirectPath(ok));

        var email = NewEmail();
        using (var register = factory.CreateBrowser())
        {
            await HttpHelpers.PostFormAsync(register, "/Account/Register", "/Account/Register", RegisterForm(email));
        }
        using var other = factory.CreateBrowser();
        var refused = await HttpHelpers.PostFormAsync(other, "/Account/Login", "/Account/DevLogin", new Dictionary<string, string> { ["email"] = email });
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
    }

    private async Task Deactivate(string email)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await manager.FindByEmailAsync(email))!;
        user.IsActive = false;
        Assert.True((await manager.UpdateAsync(user)).Succeeded);
    }
}
