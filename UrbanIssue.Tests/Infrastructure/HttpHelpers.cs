using System.Net;
using System.Text.RegularExpressions;

namespace UrbanIssue.Tests.Infrastructure;

public static partial class HttpHelpers
{
    [GeneratedRegex("""name="__RequestVerificationToken"[^>]*value="([^"]+)"|value="([^"]+)"[^>]*name="__RequestVerificationToken""")]
    private static partial Regex TokenRegex();

    /// <summary>Reads the anti-forgery token of the first form on a page.</summary>
    public static string ExtractToken(string html)
    {
        var match = TokenRegex().Match(html);
        if (!match.Success) throw new InvalidOperationException("No anti-forgery token found in the page.");
        return WebUtility.HtmlDecode(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value);
    }

    /// <summary>Loads a page (for its token), then posts the form with that token. Cookies are kept by the client.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string pageUrl, string postUrl, Dictionary<string, string> fields)
    {
        var page = await client.GetAsync(pageUrl);
        var token = ExtractToken(await page.Content.ReadAsStringAsync());
        var data = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token };
        return await client.PostAsync(postUrl, new FormUrlEncodedContent(data));
    }

    /// <summary>POST (JSON body optional) for the JSON endpoints: the anti-forgery token travels in the header, as site.js sends it.</summary>
    public static async Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string pageUrl, string postUrl, object? body = null)
    {
        var page = await client.GetAsync(pageUrl);
        var request = new HttpRequestMessage(HttpMethod.Post, postUrl);
        request.Headers.Add("RequestVerificationToken", ExtractToken(await page.Content.ReadAsStringAsync()));
        if (body != null) request.Content = System.Net.Http.Json.JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
        => await PostFormAsync(client, "/Account/Login", "/Account/Login",
            new Dictionary<string, string> { ["Email"] = email, ["Password"] = password, ["RememberMe"] = "false" });

    public static async Task<HttpClient> SignedInClientAsync(AppFactory factory, string email, string password)
    {
        var client = factory.CreateBrowser();
        var response = await LoginAsync(client, email, password);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    public static string? RedirectPath(HttpResponseMessage response)
        => response.Headers.Location is { } location ? (location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString) : null;
}
