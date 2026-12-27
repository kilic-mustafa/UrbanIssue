using System.Text.Json;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Unit;

public class AssistantChatTests
{
    [Theory]
    [InlineData("merhaba", true)]
    [InlineData("Selam Urban Asistan!", true)]
    [InlineData("Hello!", true)]
    [InlineData("Merhaba, su borusu patladı", false)]
    public void Detects_a_greeting_without_swallowing_a_report(string question, bool expected)
        => Assert.Equal(expected, AssistantChat.Greeting(question));

    [Fact]
    public void Cloud_context_contains_only_the_last_six_cloud_turns()
    {
        var turns = Enumerable.Range(1, 8).Select(id => new AssistantTurn
        {
            UserId = "a", Question = $"question {id}", Reply = $"reply {id}", UsedGemini = id != 7
        });
        var content = JsonSerializer.SerializeToElement(AssistantChat.Contents(turns, "now"));
        Assert.Equal(13, content.GetArrayLength());
        Assert.Equal("question 2", content[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal("model", content[1].GetProperty("role").GetString());
        Assert.DoesNotContain("question 7", content.ToString());
        Assert.Equal("now", content[12].GetProperty("parts")[0].GetProperty("text").GetString());
    }
}
