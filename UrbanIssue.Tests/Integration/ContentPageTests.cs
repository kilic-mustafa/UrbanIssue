using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

/// <summary>The FAQ and the contact page (PROJECT_PLAN 7.1, 8.3, task M4). Messages added by a test are removed again.</summary>
[Collection(IntegrationCollection.Name)]
public partial class ContentPageTests(AppFactory factory) : IAsyncLifetime
{
    private const string Marker = "content-test ";

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await factory.WithDbAsync(async db =>
        {
            db.ContactMessages.RemoveRange(await db.ContactMessages.Where(m => m.Subject.StartsWith(Marker)).ToListAsync());
            await db.SaveChangesAsync();
        });
    }

    private static async Task<string> BodyAsync(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    private Task<int> MessageCountAsync() => factory.WithDbAsync(db => db.ContactMessages.CountAsync());

    private static Dictionary<string, string> Form(string subject = Marker + "hello", string name = "Test Kisi", string email = "test@example.com", string body = "A message for the team.")
        => new() { ["FullName"] = name, ["Email"] = email, ["Subject"] = subject, ["Body"] = body, ["Website"] = string.Empty };

    [GeneratedRegex("<button class=\"accordion-button[^\"]*\"[^>]*>(.*?)</button>", RegexOptions.Singleline)]
    private static partial Regex QuestionPattern();

    // ---------------- FAQ ----------------

    [Fact]
    public async Task The_faq_is_an_accordion_of_eight_questions_and_the_first_one_is_open()
    {
        var html = await BodyAsync(await factory.CreateBrowser().GetAsync("/Home/Faq"));

        Assert.Equal(8, Regex.Matches(html, "class=\"accordion-item\"").Count);
        var buttons = Regex.Matches(html, "<button class=\"accordion-button([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(8, buttons.Count);
        Assert.DoesNotContain("collapsed", buttons[0]);            // the first one is open
        Assert.All(buttons.Skip(1), b => Assert.Contains("collapsed", b));
        Assert.Equal(8, Regex.Matches(html, "data-bs-parent=\"#faqAcc\"").Count);   // one at a time
        Assert.Contains("href=\"/Home/Contact\"", html);          // "Still have a question?" leads to the contact page
        Assert.DoesNotContain("Yakında", html);                   // no longer a placeholder
    }

    [Fact]
    public async Task The_faq_texts_come_from_the_language_files()
    {
        using var browser = factory.CreateBrowser();
        var turkish = await BodyAsync(await browser.GetAsync("/Home/Faq"));
        await HttpHelpers.PostFormAsync(browser, "/Home/Faq", "/Home/SetLanguage", new Dictionary<string, string> { ["culture"] = "en", ["returnUrl"] = "/Home/Faq" });
        var english = await BodyAsync(await browser.GetAsync("/Home/Faq"));

        var questionsTr = QuestionPattern().Matches(turkish).Select(m => m.Groups[1].Value.Trim()).ToList();
        var questionsEn = QuestionPattern().Matches(english).Select(m => m.Groups[1].Value.Trim()).ToList();
        Assert.Equal(8, questionsTr.Count);
        Assert.Equal(8, questionsEn.Count);
        Assert.All(questionsTr.Zip(questionsEn), pair => { Assert.NotEmpty(pair.First); Assert.NotEmpty(pair.Second); Assert.NotEqual(pair.First, pair.Second); });
        Assert.Contains("lang=\"en\"", english);
    }

    // ---------------- contact: the page ----------------

    [Fact]
    public async Task The_contact_page_has_the_form_and_the_configured_email_card()
    {
        var email = factory.Services.GetRequiredService<IConfiguration>()["Contact:Email"];

        var response = await factory.CreateBrowser().GetAsync("/Home/Contact");
        var html = await BodyAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrEmpty(email));
        Assert.Contains($"href=\"mailto:{email}\"", html);
        foreach (var field in new[] { "FullName", "Email", "Subject", "Body" }) Assert.Contains($"name=\"{field}\"", html);
        Assert.Contains("maxlength=\"2000\"", html);
        Assert.Contains("class=\"visually-hidden\" aria-hidden=\"true\"><input tabindex=\"-1\" autocomplete=\"off\" type=\"text\" id=\"Website\"", html.Replace("\r", string.Empty));   // the honeypot is invisible
        Assert.Contains("href=\"/Home/Faq\"", html);
        Assert.DoesNotContain("Yakında", html);
    }

    [Fact]
    public async Task A_signed_in_citizen_finds_the_name_and_the_address_filled_in()
    {
        using var client = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        var html = WebUtility.HtmlDecode(await BodyAsync(await client.GetAsync("/Home/Contact")));

        Assert.Contains("value=\"Elif Yılmaz\"", html);
        Assert.Contains($"value=\"{AppFactory.CitizenEmail}\"", html);
    }

    // ---------------- contact: sending ----------------

    [Fact]
    public async Task A_valid_message_is_stored_trimmed_and_the_page_thanks_once()
    {
        using var browser = factory.CreateBrowser();
        var before = await MessageCountAsync();

        var response = await HttpHelpers.PostFormAsync(browser, "/Home/Contact", "/Home/Contact",
            Form(subject: "  " + Marker + "subject  ", name: "  Ayse Test  ", body: "  Hello there  "));

        Assert.Equal("/Home/Contact", HttpHelpers.RedirectPath(response));   // post / redirect / get
        Assert.Equal(before + 1, await MessageCountAsync());
        var saved = await factory.WithDbAsync(db => db.ContactMessages.SingleAsync(m => m.Subject == Marker + "subject"));
        Assert.Equal("Ayse Test", saved.Name);
        Assert.Equal("Hello there", saved.Body);
        Assert.Equal("test@example.com", saved.Email);
        Assert.False(saved.IsRead);   // the administrator has not read it yet
        Assert.True(saved.CreatedAt > DateTime.UtcNow.AddMinutes(-1));

        var thanks = await BodyAsync(await browser.GetAsync("/Home/Contact"));
        Assert.Contains("Mesajınız alındı", thanks);
        Assert.DoesNotContain("name=\"Subject\"", thanks);
        var again = await BodyAsync(await browser.GetAsync("/Home/Contact"));     // a reload shows the form again
        Assert.Contains("name=\"Subject\"", again);
        Assert.DoesNotContain("Mesajınız alındı", again);
    }

    [Fact]
    public async Task An_empty_form_shows_the_errors_and_stores_nothing()
    {
        var before = await MessageCountAsync();

        var response = await HttpHelpers.PostFormAsync(factory.CreateBrowser(), "/Home/Contact", "/Home/Contact",
            new Dictionary<string, string> { ["FullName"] = "  ", ["Email"] = string.Empty, ["Subject"] = string.Empty, ["Body"] = string.Empty, ["Website"] = string.Empty });
        var html = await BodyAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4, Regex.Matches(html, "class=\"field-error[^\"]*\"[^>]*>[^<]+<").Count);
        Assert.Equal(before, await MessageCountAsync());
    }

    [Theory]
    [InlineData("Email", "not-an-address")]
    [InlineData("Body", "2001 characters")]
    public async Task A_bad_address_or_a_too_long_text_is_refused(string field, string value)
    {
        var before = await MessageCountAsync();
        var form = Form();
        form[field] = field == "Body" ? new string('x', 2001) : value;

        var response = await HttpHelpers.PostFormAsync(factory.CreateBrowser(), "/Home/Contact", "/Home/Contact", form);
        var html = await BodyAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches($"<span[^>]*data-valmsg-for=\"{field}\"[^>]*class=\"field-error field-validation-error\"|class=\"field-error field-validation-error\"[^>]*data-valmsg-for=\"{field}\"", html);
        Assert.Equal(before, await MessageCountAsync());
    }

    [Fact]
    public async Task What_the_visitor_typed_comes_back_encoded_so_a_script_cannot_run()
    {
        var form = Form(subject: string.Empty, body: "<script>alert('x')</script>");

        var html = await BodyAsync(await HttpHelpers.PostFormAsync(factory.CreateBrowser(), "/Home/Contact", "/Home/Contact", form));

        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;alert", html);
    }

    [Fact]
    public async Task A_filled_honeypot_looks_like_a_success_but_stores_nothing()
    {
        using var browser = factory.CreateBrowser();
        var before = await MessageCountAsync();
        var form = Form();
        form["Website"] = "http://spam.example";

        var response = await HttpHelpers.PostFormAsync(browser, "/Home/Contact", "/Home/Contact", form);

        Assert.Equal("/Home/Contact", HttpHelpers.RedirectPath(response));
        Assert.Contains("Mesajınız alındı", await BodyAsync(await browser.GetAsync("/Home/Contact")));
        Assert.Equal(before, await MessageCountAsync());
    }

    [Fact]
    public async Task A_post_without_the_anti_forgery_token_is_refused()
    {
        var before = await MessageCountAsync();

        var response = await factory.CreateBrowser().PostAsync("/Home/Contact", new FormUrlEncodedContent(Form()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await MessageCountAsync());
    }

    [Fact]
    public async Task The_navigation_pages_are_reachable_for_visitors_and_citizens()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);

        foreach (var client in new[] { factory.CreateBrowser(), citizen })
            foreach (var url in new[] { "/Home/Faq", "/Home/Contact" })
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }
}
