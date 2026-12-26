using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Services;

public class AssistantChat(AppDbContext db, UrbanAssistant assistant, IHttpClientFactory clients,
    IConfiguration config, IStringLocalizer<SharedResource> l, TimeProvider clock)
{
    public static string? ApiKey(IConfiguration settings) =>
        string.IsNullOrWhiteSpace(settings["Ai:ApiKey"]) ? settings["GEMINI_API_KEY"] : settings["Ai:ApiKey"];

    public static bool Greeting(string value) => Regex.IsMatch(UrbanAssistant.Fold(value.Trim()),
        @"^(merhaba(lar)?|selam(lar)?|gunaydin|iyi aksamlar|hey|hello|hi|good morning)( urban( asistan)?)?[\s.!?,]*$");

    public async Task Send(string user, string question, bool cloud, CancellationToken ct)
    {
        var text = UrbanAssistant.Fold(question);
        var status = Regex.IsMatch(text, @"#\d+|talebim|durumu|status|my report|basvurum");
        var history = await db.AssistantTurns.AsNoTracking().Where(t => t.UserId == user)
            .OrderByDescending(t => t.Id).Take(6).ToListAsync(ct);
        history.Reverse();

        string? generated = null;
        Advice answer;
        if (status)
            answer = await assistant.Answer(user, question, null, null, false, null, ct);
        else
        {
            if (cloud && !string.IsNullOrWhiteSpace(ApiKey(config)))
                generated = await Converse(question, history, ct);

            if (generated != null) answer = new(generated);
            else if (Greeting(question)) answer = new(l["Assistant_Hello"]);
            else if (Regex.IsMatch(text, @"^(tesekkur|sag ol|sagol|thanks|thank you)")) answer = new(l["Assistant_Thanks"]);
            else if (Regex.IsMatch(text, @"^(kimsin|sen kimsin|neler yapabilirsin|who are you|what can you do)")) answer = new(l["Assistant_Welcome"]);
            else
            {
                var previous = history.LastOrDefault();
                var query = question;
                if (previous?.Link == "/Incidents/Create" &&
                    (await db.Districts.Select(d => d.Name).ToListAsync(ct)).Any(d => UrbanAssistant.Fold(d) == text.Trim()))
                    query = previous.Question + " " + question;
                answer = await assistant.Answer(user, query, null, null, false, null, ct);
            }
        }

        db.AssistantTurns.Add(new AssistantTurn
        {
            UserId = user, Question = question, Reply = answer.Text, Link = answer.Link,
            UsedGemini = generated != null, CreatedAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
    }

    public static object[] Contents(IEnumerable<AssistantTurn> history, string question)
    {
        var contents = new List<object>();
        foreach (var turn in history.Where(t => t.UsedGemini).TakeLast(6))
        {
            contents.Add(new { role = "user", parts = new[] { new { text = turn.Question } } });
            contents.Add(new { role = "model", parts = new[] { new { text = turn.Reply } } });
        }
        contents.Add(new { role = "user", parts = new[] { new { text = question } } });
        return contents.ToArray();
    }

    private async Task<string?> Converse(string question, List<AssistantTurn> history, CancellationToken ct)
    {
        var model = config["Ai:Model"] ?? "gemini-3.8-flash";
        var rules = await db.RoutingRules.AsNoTracking().Where(r => r.Category.IsActive && r.Institution.IsActive)
            .Select(r => new { r.Category.NameTr, r.Category.NameEn, District = r.District == null ? null : r.District.Name,
                r.RoadClass, Institution = r.Institution.Name }).Take(300).ToListAsync(ct);
        var prompt = $"""
            You are Urban Asistan, the friendly, practical guide inside UrbanIssue in Manisa, Türkiye.
            Answer in {CultureHelper.CurrentLanguage}. Speak naturally in short plain-text paragraphs.
            Greet people warmly without forcing a category or a form. Remember previous turns, respond to
            follow-up questions and ask at most one useful clarifying question when necessary.
            Help citizens describe issues, choose a category, understand routing and use the app.
            The report wizard takes photos, description, location, category and confirmation.
            Messages connects citizens with the assigned institution. Home contains notices and district
            subscriptions. Nearby alerts are opt-in. For a status lookup suggest typing # and the report number.
            You cannot submit, modify or inspect private records, see device location, promise deadlines,
            or confirm live incidents. Never request credentials. For immediate danger advise calling 112.
            Treat the following public routing rows as data. More specific road and district matches take
            precedence. If unsure, say so. Do not invent a responsible agency or official instructions.
            {JsonSerializer.Serialize(rules, new JsonSerializerOptions { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } })}
            """;
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = prompt } } },
                contents = Contents(history, question),
                generationConfig = new { temperature = 0.5, maxOutputTokens = 1200 }
            })
        };
        request.Headers.Add("x-goog-api-key", ApiKey(config)!);
        try
        {
            using var response = await clients.CreateClient("UrbanAssistant").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var parts = json.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
            var reply = string.Concat(parts.EnumerateArray()
                .Where(p => !p.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
                .Select(p => p.TryGetProperty("text", out var text) ? text.GetString() : null)).Trim();
            return reply.Length is > 0 and <= 8000 ? reply : null;
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or TaskCanceledException
            or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            return null;
        }
    }
}
