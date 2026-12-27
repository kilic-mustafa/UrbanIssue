using System.Text.Json;

namespace UrbanIssue.Web.Services;

/// <summary>One call to the Gemini API. A busy or slow model is followed by a second, light one, so an answer usually arrives.</summary>
public static class Gemini
{
    public const string DefaultModel = "gemini-3.5-flash-lite";
    public const string BackupModel = "gemini-flash-lite-latest";

    /// <summary>The reply text, or null when no model answered (the caller then answers locally).</summary>
    public static async Task<string?> Generate(HttpClient client, IConfiguration config, object body, CancellationToken ct)
    {
        var key = AssistantChat.ApiKey(config);
        if (string.IsNullOrWhiteSpace(key)) return null;
        foreach (var model in new[] { config["Ai:Model"] ?? DefaultModel, BackupModel }.Distinct())
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
            {
                Content = JsonContent.Create(body)
            };
            request.Headers.Add("x-goog-api-key", key);
            try
            {
                using var response = await client.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) continue;
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                var parts = json.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
                var reply = string.Concat(parts.EnumerateArray()
                    .Where(p => !p.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
                    .Select(p => p.TryGetProperty("text", out var text) ? text.GetString() : null)).Trim();
                if (reply.Length is > 0 and <= 8000) return reply;
            }
            catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or TaskCanceledException
                or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
            {
                // try the next model
            }
        }
        return null;
    }
}
