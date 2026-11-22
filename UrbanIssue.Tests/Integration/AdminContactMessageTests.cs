using System.Net;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Integration;

/// <summary>E4: the list of messages sent through the contact form (the form itself is task M4).</summary>
[Collection(IntegrationCollection.Name)]
public class AdminContactMessageTests(AppFactory factory)
{
    private Task<bool> IsReadAsync(int id) => factory.WithDbAsync(db => db.ContactMessages.Where(m => m.Id == id).Select(m => m.IsRead).SingleAsync());

    [Fact]
    public async Task The_list_shows_the_newest_first_and_marks_the_unread_ones()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var now = DateTime.UtcNow;
        var oldRead = await scope.AddContactMessageAsync("Old", isRead: true, createdAt: now.AddMinutes(-30));
        var newest = await scope.AddContactMessageAsync("Newest", createdAt: now.AddMinutes(-1));
        using var admin = await AdminHttp.AdminAsync(factory);

        var html = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/ContactMessages"));

        var tbody = html[html.IndexOf("<tbody>", StringComparison.Ordinal)..];
        Assert.True(tbody.IndexOf(scope.Name("Newest"), StringComparison.Ordinal) < tbody.IndexOf(scope.Name("Old"), StringComparison.Ordinal));
        Assert.Contains($"/Admin/ContactMessages/Details/{newest.Id}", html);
        Assert.Contains("class=\"clickable unread\"", html);
        Assert.Contains("Okundu", html);
        Assert.Contains("Yeni", html);
        var unreadInDb = await factory.WithDbAsync(db => db.ContactMessages.CountAsync(m => !m.IsRead));
        Assert.Contains($"{unreadInDb} okunmamış mesaj", html);
        Assert.True(await IsReadAsync(oldRead.Id));
    }

    [Fact]
    public async Task Opening_a_message_shows_it_and_marks_it_read_and_the_counter_goes_down()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var message = await scope.AddContactMessageAsync("Question", body: "Line one\nLine <b>two</b>");
        using var admin = await AdminHttp.AdminAsync(factory);
        var before = await factory.WithDbAsync(db => db.ContactMessages.CountAsync(m => !m.IsRead));

        var response = await admin.GetAsync($"/Admin/ContactMessages/Details/{message.Id}");
        var html = await AdminHttp.TextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(scope.Name("Question"), html);
        Assert.Contains("Test Sender", html);
        Assert.Contains("mailto:" + scope.Email("sender"), html);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("Line &lt;b&gt;two&lt;/b&gt;", raw); // the text is encoded, never markup
        Assert.DoesNotContain("<b>two</b>", raw);
        Assert.True(await IsReadAsync(message.Id));
        var after = await factory.WithDbAsync(db => db.ContactMessages.CountAsync(m => !m.IsRead));
        Assert.Equal(before - 1, after);

        // opening it again changes nothing
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/Admin/ContactMessages/Details/{message.Id}")).StatusCode);
        Assert.Equal(after, await factory.WithDbAsync(db => db.ContactMessages.CountAsync(m => !m.IsRead)));
    }

    [Fact]
    public async Task An_unknown_message_is_a_404()
    {
        using var admin = await AdminHttp.AdminAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Admin/ContactMessages/Details/2147483647")).StatusCode);
    }

    [Fact]
    public async Task The_list_is_paged_by_twenty()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        for (var i = 0; i < 22; i++) await scope.AddContactMessageAsync($"Bulk{i:00}", isRead: true, createdAt: DateTime.UtcNow.AddMinutes(-i));
        using var admin = await AdminHttp.AdminAsync(factory);
        var total = await factory.WithDbAsync(db => db.ContactMessages.CountAsync());

        Assert.Contains($"{total} kayıttan 1–20 arası gösteriliyor", await AdminHttp.TextAsync(await admin.GetAsync("/Admin/ContactMessages")));
        Assert.Contains($"{total} kayıttan 21–{total} arası gösteriliyor", await AdminHttp.TextAsync(await admin.GetAsync("/Admin/ContactMessages?page=2")));
    }

    [Fact]
    public async Task A_long_message_is_shortened_in_the_list_but_complete_in_the_details()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var body = new string('a', 300) + "ENDMARK";
        var message = await scope.AddContactMessageAsync("Long", body: body, createdAt: DateTime.UtcNow.AddSeconds(30));
        using var admin = await AdminHttp.AdminAsync(factory);

        var list = await AdminHttp.TextAsync(await admin.GetAsync("/Admin/ContactMessages"));
        Assert.DoesNotContain("ENDMARK", list);
        Assert.Contains("…", list);
        Assert.Contains("ENDMARK", await AdminHttp.TextAsync(await admin.GetAsync($"/Admin/ContactMessages/Details/{message.Id}")));
    }
}
