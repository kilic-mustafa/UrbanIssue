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

    /// <summary>Small talk and questions about the app that need no category: (words, resource key, page).</summary>
    private static readonly (string Pattern, string Key, string? Link)[] Intents =
    [
        (@"nasilsin|naber|ne haber|how are you", "Assistant_HowAreYou", null),
        (@"^(tesekkur|sag ?ol|eyvallah|thanks|thank you)", "Assistant_Thanks", null),
        (@"gorusuruz|hosca ?kal|gule gule|^bye|goodbye", "Assistant_Bye", null),
        (@"kimsin|neler yapabilirsin|yardim eder|who are you|what can you|help me", "Assistant_Welcome", null),
        (@"ne kadar sur(er|ede)|kac gunde|ne zaman coz|how long (does|will|do)", "Assistant_Time", "/#speed"),
        (@"yakinim|cevremde|near me|nearby", "Assistant_Nearby", "/Explore"),
        (@"harita|\bmap\b", "Assistant_Map", "/Explore/Map"),
        (@"nasil destek|destekle|upvote|how.*support", "Assistant_Support", "/Explore"),
        (@"sifre|password", "Assistant_Password", "/Profile"),
        (@"mesaj (at|yaz|gonder)|kurum(a|la) (yaz|mesaj|iletisim)|message the", "Assistant_Message", "/Messages"),
        (@"foto\w* (nasil|ekle|yukle|kac)|kac foto|how.*photo", "Assistant_Photo", "/Incidents/Create"),
        (@"gizli|kisisel veri|kimler gor|privacy|who can see", "Assistant_Privacy", null)
    ];

    public static (string Key, string? Link)? Intent(string question)
    {
        var text = UrbanAssistant.Fold(question.Trim());
        if (text.Length > 90) return null; // a long message describes a problem
        foreach (var (pattern, key, link) in Intents)
            if (Regex.IsMatch(text, pattern)) return (key, link);
        return null;
    }

    /// <summary>A text that names a kind of problem is a report being described: it goes to the AI, not to a ready answer.</summary>
    private async Task<bool> NamesProblem(string question, CancellationToken ct)
        => UrbanAssistant.Match(question, await db.Categories.AsNoTracking().ToListAsync(ct)) != null;

    public async Task Send(string user, string question, CancellationToken ct)
    {
        var text = UrbanAssistant.Fold(question);
        var history = await db.AssistantTurns.AsNoTracking().Where(t => t.UserId == user)
            .OrderByDescending(t => t.Id).Take(6).ToListAsync(ct);
        history.Reverse();

        string? generated = null;
        Advice answer;
        if (UrbanAssistant.AsksStatus(question))
            answer = await assistant.Answer(user, question, ct); // own records stay on the server
        // greetings and the usual questions about the app are answered at once, without asking the AI
        else if (Greeting(question)) answer = new(l["Assistant_Hello"]);
        else if (Intent(question) is { } known && !await NamesProblem(question, ct)) answer = new(l[known.Key], Link: known.Link);
        else
        {
            if (!string.IsNullOrWhiteSpace(ApiKey(config)))
                generated = await Converse(question, history, ct);

            if (generated != null) answer = new(generated);
            else if (Greeting(question)) answer = new(l["Assistant_Hello"]);
            else if (Intent(question) is { } intent) answer = new(l[intent.Key], Link: intent.Link);
            else
            {
                var previous = history.LastOrDefault();
                var query = question;
                if (previous?.Link == "/Incidents/Create" &&
                    (await db.Districts.Select(d => d.Name).ToListAsync(ct)).Any(d => UrbanAssistant.Fold(d) == text.Trim()))
                    query = previous.Question + " " + question;
                answer = await assistant.Answer(user, query, ct);
            }
        }

        db.AssistantTurns.Add(new AssistantTurn
        {
            UserId = user, Question = question, Reply = answer.Text, Link = answer.Link,
            UsedGemini = generated != null, CreatedAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
    }

    private static readonly (string Pattern, string Key, string? Link)[] GuestIntents =
    [
        (@"kayit|uye (ol|olun)|hesap (ac|olustur)|sign ?up|regist|create (an )?account", "Guest_Register", "/Account/Register"),
        (@"giris yap|oturum|log ?in|sign ?in|sifre|password", "Guest_Login", "/Account/Login"),
        (@"nasil calis|ne ise yarar|(urbanissue|site|uygulama).*nedir|how (does|it).*work|what is (urbanissue|this)", "Guest_How", "/Home/Faq"),
        (@"nasil.*(bildir|sikayet)|(bildir|sikayet).*nasil|how.*report", "Guest_Report", "/Account/Register"),
        (@"(kayit|uye) olmadan|hesapsiz|without.*account", "Guest_WithoutAccount", "/Explore")
    ];

    /// <summary>One answer for a visitor: no history, no records, nothing saved.</summary>
    public async Task<Advice> Guest(string question, CancellationToken ct)
    {
        if (UrbanAssistant.AsksStatus(question)) return new(l["Guest_Status"], Link: "/Account/Login");
        if (Greeting(question)) return new(l["Assistant_Hello"]);
        var ready = GuestAnswer(question);
        if (ready != null && question.Trim().Length <= 90 && !await NamesProblem(question, ct)) return ready;

        if (!string.IsNullOrWhiteSpace(ApiKey(config)))
        {
            var prompt = $"""
                You are Urban Asistan, the friendly guide of UrbanIssue, a website where citizens of Manisa, Türkiye
                report urban problems. You are talking to a visitor who has not signed in.
                Answer in {CultureHelper.CurrentLanguage}, in a few short plain-text sentences, without markdown.
                Signing up: the "Kayıt ol" / "Sign up" button asks for full name, e-mail and a password of at least
                8 characters with a letter and a digit, and acceptance of the privacy notice. No phone number.
                Call the pages by their names on the site: Keşfet / Explore, Duyurular / Announcements, SSS / FAQ,
                İletişim / Contact, Giriş yap / Sign in.
                Reporting needs an account: photo, description, location on the map, category, confirmation.
                The report goes to the responsible institution and its status (new, under review, in progress,
                solved, rejected) can be followed; the citizen can message that institution.
                Without an account a visitor can browse public reports and the map (Explore), announcements and FAQ.
                There is no password reset by e-mail yet; the contact form is used for that.
                Do not invent features, deadlines or agencies. Never ask for passwords or personal data.
                Mention 112 only when the visitor describes an immediate danger. Never mention which model or service you are.
                """;
            var generated = await Gemini.Generate(clients.CreateClient("UrbanAssistant"), config, new
            {
                systemInstruction = new { parts = new[] { new { text = prompt } } },
                contents = Contents([], question),
                generationConfig = new { temperature = 0.4, maxOutputTokens = 600 }
            }, ct);
            if (generated != null) return new(generated);
        }

        return ready ?? new(l["Guest_Default"], Link: "/Home/Faq");
    }

    private Advice? GuestAnswer(string question)
    {
        var text = UrbanAssistant.Fold(question.Trim());
        // "without an account" also mentions the account: it has to be tried before signing up
        foreach (var (pattern, key, link) in GuestIntents.OrderBy(i => i.Key != "Guest_WithoutAccount"))
            if (Regex.IsMatch(text, pattern)) return new(l[key], Link: link);
        return null;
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
            Messages connects citizens with the assigned institution. The Announcements page lists institution
            notices and district subscriptions. Explore lists public reports and has opt-in nearby alerts.
            Write plain text without markdown, and never mention which model or service you are. For a status lookup suggest typing # and the report number.
            You cannot submit, modify or inspect private records, see device location, promise deadlines,
            or confirm live incidents. Never request credentials. For immediate danger advise calling 112.
            Treat the following public routing rows as data. More specific road and district matches take
            precedence. If unsure, say so. Do not invent a responsible agency or official instructions.
            {JsonSerializer.Serialize(rules, new JsonSerializerOptions { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } })}
            """;
        return await Gemini.Generate(clients.CreateClient("UrbanAssistant"), config, new
        {
            systemInstruction = new { parts = new[] { new { text = prompt } } },
            contents = Contents(history, question),
            generationConfig = new { temperature = 0.5, maxOutputTokens = 1200 }
        }, ct);
    }
}
