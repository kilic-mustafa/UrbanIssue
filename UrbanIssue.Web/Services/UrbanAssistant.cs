using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public record Advice(string Text, int? CategoryId = null, string? Link = null);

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

    public async Task<Advice> Answer(string user, string question, int? districtId, RoadClass? road,
        bool cloud, byte[]? image, CancellationToken ct)
    {
        var text = Fold(question);
        if (Regex.IsMatch(text, @"#\d+|talebim|durumu|status|my report|basvurum"))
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
                new($"#{item.Id} · {l[StatusHelper.ResourceKey(item.Status)]}", Link: $"/Incidents/Details/{item.Id}");
        }
        if (Regex.IsMatch(text, "duyuru|announcement|maintenance")) return new(l["City_FollowHelp"], Link: "/#city");
        if (Regex.IsMatch(text, "nasil bildir|nasil talep|how to report|how do i report")) return new(l["City_How"], Link: "/Incidents/Create");
        var categories = await db.Categories.AsNoTracking().Where(c => c.IsActive).ToListAsync(ct);
        var districts = await db.Districts.AsNoTracking().ToListAsync(ct);
        var district = districtId.HasValue ? districts.Find(d => d.Id == districtId)
            : districts.OrderByDescending(d => d.Name.Length).FirstOrDefault(d => text.Contains(Fold(d.Name)));
        var category = Match(text, categories);
        var extra = "";
        if (cloud && !string.IsNullOrWhiteSpace(AssistantChat.ApiKey(config)))
        {
            var answer = await Gemini(question, categories, image, ct);
            category = categories.Find(c => c.Id == answer.Id) ?? category;
            extra = answer.Guidance;
        }
        var warning = Regex.IsMatch(text, "yangin|elektrik kacagi|gaz kokusu|fire hazard|gas leak|acil tehlike")
            ? l["City_Risk"].Value + " " : "";
        if (category == null) return new(warning + (extra.Length > 0 ? extra : l["City_Explain"].Value), Link: "/Incidents/Create");
        var cityId = district?.CityId ?? await db.Cities.OrderBy(c => c.Id).Select(c => c.Id).FirstOrDefaultAsync(ct);
        var result = await routing.ResolveAsync(category.Id, cityId, district?.Id, road, ct);
        var name = StatusHelper.CategoryName(category);
        var target = result.InstitutionName ?? l["City_Review"].Value;
        var guidance = district == null ? l["City_Approx"].Value : district.Name;
        return new($"{warning}{name} · {target} ({guidance}). {extra}".Trim(), category.Id, "/Incidents/Create");
    }

    private async Task<(int? Id, string Guidance)> Gemini(string question, List<Category> categories, byte[]? image, CancellationToken ct)
    {
        var model = config["Ai:Model"] ?? "gemini-3.8-flash";
        var catalog = categories.Select(c => new { c.Id, c.NameEn, c.NameTr });
        var parts = new List<object> { new { text = question } };
        if (image != null) parts.Add(new { inlineData = new { mimeType = "image/jpeg", data = Convert.ToBase64String(image) } });
        var prompt = $"You are Urban Asistan for Manisa. Respond in {CultureHelper.CurrentLanguage}. " +
            "Classify the report. Return JSON with id (integer or null) and guidance (one short practical sentence). " +
            "Do not claim a report was filed, name institutions, supply URLs or ask for personal data. Categories: " +
            JsonSerializer.Serialize(catalog);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = prompt } } },
                contents = new[] { new { role = "user", parts } },
                generationConfig = new { responseMimeType = "application/json", temperature = 0.1 }
            })
        };
        request.Headers.Add("x-goog-api-key", AssistantChat.ApiKey(config)!);
        try
        {
            using var response = await clients.CreateClient("UrbanAssistant").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return (null, "");
            using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var raw = data.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
            using var result = JsonDocument.Parse(raw ?? "");
            var root = result.RootElement;
            var guidance = root.GetProperty("guidance").GetString() ?? "";
            return (root.GetProperty("id").Deserialize<int?>(), guidance.Length <= 300 ? guidance : "");
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or TaskCanceledException
            or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            return (null, "");
        }
    }
}
