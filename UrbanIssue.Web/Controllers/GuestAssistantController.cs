using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// The assistant of a visitor who has not signed in: questions about signing up and using the app.
/// Nothing is stored, and the requests of one address are limited because each may call the AI service.
/// </summary>
[AllowAnonymous]
public class GuestAssistantController(IStringLocalizer<SharedResource> l) : Controller
{
    public const string RateLimit = "guest-assistant";
    public const int RequestsPerMinute = 10;

    [HttpGet]
    public IActionResult Panel() => PartialView("_GuestChat");

    [HttpPost, EnableRateLimiting(RateLimit)]
    public async Task<IActionResult> Ask([FromServices] AssistantChat chat, string? question, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(question) || question.Length > 500) return BadRequest();
        var answer = await chat.Guest(question.Trim(), ct);
        var link = answer.Link != null && Url.IsLocalUrl(answer.Link) ? answer.Link : null;
        return Json(new { reply = answer.Text, link, linkText = l["Assistant_Open"].Value });
    }
}
