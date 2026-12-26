using System.Net;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class AssistantConversationTests(AppFactory factory)
{
    [Fact]
    public async Task Assistant_has_a_private_thread_with_local_greeting_and_clear_action()
    {
        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        const string url = "/Messages/Assistant";
        Assert.Contains(url, await citizen.GetStringAsync("/Messages"));
        Assert.Contains(url, await citizen.GetStringAsync("/Incidents"));
        var sent = await HttpHelpers.PostFormAsync(citizen, url, "/Messages/AskAssistant", new() { ["question"] = "merhaba" });
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
        var html = await citizen.GetStringAsync(url);
        Assert.Contains("merhaba", html);
        Assert.Contains("Merhaba!", WebUtility.HtmlDecode(html));
        using var staff = await HttpHelpers.SignedInClientAsync(factory, AppFactory.InstitutionEmail, AppFactory.DemoPassword);
        Assert.NotEqual(HttpStatusCode.OK, (await staff.GetAsync(url)).StatusCode);
        await HttpHelpers.PostFormAsync(citizen, url, "/Messages/ClearAssistant", new());
        Assert.DoesNotContain("<span>merhaba</span>", await citizen.GetStringAsync(url));
    }
}
