using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public record Advice(string Text, int? CategoryId = null, string? Link = null, string? Hint = null);

public class UrbanAssistant(AppDbContext db, RoutingService routing, IStringLocalizer<SharedResource> l,
    IHttpClientFactory clients, IConfiguration config)
{
    private static readonly Dictionary<string, string> Topics = new()
    {
        ["Rubbish & Waste"] = "cop|atik|konteyner|garbage|litter|trash|waste",
        ["Graffiti & Vandalism"] = "grafiti|graffiti|vandal|duvar yazisi",
        ["Roads & Potholes"] = "asfalt|cukur|bozuk yol|pothole|road|yol bozuk",
        ["Pavement & Footpath"] = "kaldirim|yaya yolu|pavement|sidewalk",
        ["Water & Sewerage"] = "su kacagi|su patla|su boru|su kesinti|kanalizasyon|logar|rogar|sewer|water|sizinti",
        ["Street Lighting"] = "aydinlatma|sokak lamba|sokak isigi|street light|streetlight",
        ["Parks & Green Spaces"] = "agac|yesil alan|oyun parki|parkta|bahce|tree|playground",
        ["Traffic Signs & Signals"] = "trafik|levha|sinyal|traffic|tabela",
        ["Abandoned Vehicle"] = "terk edil|hurda|abandoned",
        ["Noise"] = "gurultu|noise|loud music"
    };

    public static string Fold(string input) => input.ToLowerInvariant().Replace('İ','i').Replace('ı','i')
        .Replace('ç','c').Replace('ğ','g').Replace('ş','s').Replace('ö','o').Replace('ü','u');

    public static Category? Match(string input, IEnumerable<Category> categories)
    {
        var text = Fold(input);
        return categories.Where(c => c.IsActive).Select(c => new
        {
            Category = c,
            Score = new[] { c.NameTr, c.NameEn }.Concat(Topics.GetValueOrDefault(c.NameEn, "").Split('|'))
                .Select(Fold).Where(term => term.Length > 2 && text.Contains(term)).Select(term => term.Length)
                .DefaultIfEmpty().Max()
        }).Where(x => x.Score > 0).OrderByDescending(x => x.Score).Select(x => x.Category).FirstOrDefault();
    }

    /// <summary>Does the text ask about the writer's own reports? A description such as "the road is in a bad state" must not count.</summary>
    public static bool AsksStatus(string question) => Regex.IsMatch(Fold(question),
        @"#\d+|talebim|basvurum|bildirimim|(talep|talebin|basvuru|bildirim)\w* durum|status of|my (last )?report");

    /// <summary>The category of a report being written (the wizard), with a short tip when the AI gives one.</summary>
    public async Task<Advice> Suggest(string description, int? districtId, RoadClass? road, byte[]? image, CancellationToken ct)
    {
        var categories = await db.Categories.AsNoTracking().Where(c => c.IsActive).ToListAsync(ct);
        var category = Match(description, categories);
        var (id, guidance) = await Classify(description, categories, image, ct);
        category = categories.Find(c => c.Id == id) ?? category;
        return category == null ? new("") : new(StatusHelper.CategoryName(category), category.Id, Hint: guidance);
    }

    /// <summary>The answer of the built-in rules, used for status questions and when the AI does not answer.</summary>
    public async Task<Advice> Answer(string user, string question, CancellationToken ct)
    {
        var text = Fold(question);
        if (AsksStatus(question))
        {
            var number = Regex.Match(text, @"#?(\d+)");
            var mine = db.Incidents.Where(i => i.CitizenId == user);
            if (number.Success)
            {
                if (!int.TryParse(number.Groups[1].Value, out var id)) return new(l["City_NoIssue"]);
                mine = mine.Where(i => i.Id == id);
            }
            var item = await mine.OrderByDescending(i => i.CreatedAt).Select(i => new { i.Id, i.Status }).FirstOrDefaultAsync(ct);
            return item == null ? new(l["City_NoIssue"]) :
                new(l.Named("Assistant_StatusReply", new { id = item.Id, status = l[StatusHelper.ResourceKey(item.Status)].Value }),
                    Link: $"/Incidents/Details/{item.Id}");
        }
        if (Regex.IsMatch(text, "duyuru|announcement|maintenance")) return new(l["City_FollowHelp"], Link: "/Announcements");
        if (Regex.IsMatch(text, "nasil.*bildir|nasil talep|how (to|do i|can i) report")) return new(l["City_How"], Link: "/Incidents/Create");
        var categories = await db.Categories.AsNoTracking().Where(c => c.IsActive).ToListAsync(ct);
        var districts = await db.Districts.AsNoTracking().ToListAsync(ct);
        var district = districts.OrderByDescending(d => d.Name.Length).FirstOrDefault(d => text.Contains(Fold(d.Name)));
        var category = Match(text, categories);
        var warning = Regex.IsMatch(text, "yangin|elektrik kacagi|gaz kokusu|fire hazard|gas leak|acil tehlike")
            ? l["City_Risk"].Value + " " : "";
        if (category == null) return new(warning + l["City_Explain"].Value, Link: "/Incidents/Create");
        var cityId = district?.CityId ?? await db.Cities.OrderBy(c => c.Id).Select(c => c.Id).FirstOrDefaultAsync(ct);
        var result = await routing.ResolveAsync(category.Id, cityId, district?.Id, null, ct);
        var reply = l.Named("Assistant_Route", new
        {
            category = StatusHelper.CategoryName(category),
            institution = result.InstitutionName ?? l["City_Review"].Value
        });
        if (district == null) reply += " " + l["Assistant_RouteDistrict"].Value;
        return new(warning + reply, category.Id, "/Incidents/Create");
    }

    private async Task<(int? Id, string Guidance)> Classify(string question, List<Category> categories, byte[]? image, CancellationToken ct)
    {
        var catalog = categories.Select(c => new { c.Id, c.NameEn, c.NameTr });
        var parts = new List<object> { new { text = question } };
        if (image != null) parts.Add(new { inlineData = new { mimeType = "image/jpeg", data = Convert.ToBase64String(image) } });
        var prompt = $"You are Urban Asistan for Manisa. Respond in {CultureHelper.CurrentLanguage}. " +
            "Classify the report. Return JSON with id (integer or null) and guidance (one short practical sentence). " +
            "If a photo is attached, use it too. Do not claim a report was filed, name institutions, supply URLs or ask for personal data. Categories: " +
            JsonSerializer.Serialize(catalog);
        var raw = await Gemini.Generate(clients.CreateClient("UrbanAssistant"), config, new
        {
            systemInstruction = new { parts = new[] { new { text = prompt } } },
            contents = new[] { new { role = "user", parts } },
            generationConfig = new { responseMimeType = "application/json", temperature = 0.1 }
        }, ct);
        if (raw == null) return (null, "");
        try
        {
            using var result = JsonDocument.Parse(raw);
            var root = result.RootElement;
            var guidance = root.GetProperty("guidance").GetString() ?? "";
            return (root.GetProperty("id").Deserialize<int?>(), guidance.Length <= 300 ? guidance : "");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return (null, "");
        }
    }
}
