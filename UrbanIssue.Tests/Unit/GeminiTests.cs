using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Unit;

public class GeminiTests
{
    private sealed class FakeHandler(Func<string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Models { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var model = request.RequestUri!.Segments[^1].Split(':')[0];
            Models.Add(model);
            return Task.FromResult(answer(model));
        }
    }

    private static IConfiguration Config(string? key)
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:ApiKey"] = key }).Build();

    private static HttpResponseMessage Reply(string text) => new(HttpStatusCode.OK)
    {
        Content = new StringContent("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"" + text + "\"}]}}]}", Encoding.UTF8, "application/json")
    };

    [Fact]
    public async Task A_busy_model_is_followed_by_the_backup_model()
    {
        var handler = new FakeHandler(model => model == Gemini.DefaultModel ? new(HttpStatusCode.ServiceUnavailable) : Reply("tamam"));
        var text = await Gemini.Generate(new HttpClient(handler), Config("key"), new { }, CancellationToken.None);
        Assert.Equal("tamam", text);
        Assert.Equal([Gemini.DefaultModel, Gemini.BackupModel], handler.Models);
    }

    [Fact]
    public async Task Without_a_key_nothing_is_sent()
    {
        var handler = new FakeHandler(_ => Reply("x"));
        Assert.Null(await Gemini.Generate(new HttpClient(handler), Config(""), new { }, CancellationToken.None));
        Assert.Empty(handler.Models);
    }

    [Theory]
    [InlineData("nasılsın", "Assistant_HowAreYou")]
    [InlineData("Sorunlar ne kadar sürede çözülüyor?", "Assistant_Time")]
    [InlineData("Yakınımdaki sorunları nasıl görürüm?", "Assistant_Nearby")]
    [InlineData("şifremi unuttum", "Assistant_Password")]
    [InlineData("Teşekkür ederim", "Assistant_Thanks")]
    public void Small_talk_and_app_questions_have_ready_answers(string question, string key)
        => Assert.Equal(key, AssistantChat.Intent(question)?.Key);

    [Theory]
    [InlineData("Sokakta lamba yanmıyor")]
    [InlineData("Yolun durumu çok kötü, çukur var")]
    public void A_report_is_not_taken_for_small_talk_or_a_status_question(string text)
    {
        Assert.Null(AssistantChat.Intent(text));
        Assert.False(UrbanAssistant.AsksStatus(text));
    }

    [Theory]
    [InlineData("Son talebimin durumu ne?")]
    [InlineData("#12 ne oldu")]
    [InlineData("status of my report")]
    public void Questions_about_own_reports_are_recognised(string text)
        => Assert.True(UrbanAssistant.AsksStatus(text));
}
