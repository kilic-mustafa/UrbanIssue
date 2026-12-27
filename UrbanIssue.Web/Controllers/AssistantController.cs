using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

[Authorize(Roles = AppRoles.Citizen)]
public class AssistantController(UrbanAssistant assistant) : Controller
{
    /// <summary>Questions and category suggestions of one citizen share this limit: each may call the AI service.</summary>
    public const string RateLimit = "assistant";
    public const int RequestsPerMinute = 20;

    /// <summary>The category suggestion of the report wizard (urban-assistant.js). The first photo comes resized, without its EXIF data.</summary>
    [HttpPost, RequestSizeLimit(2_200_000), EnableRateLimiting(RateLimit)]
    public async Task<IActionResult> Ask(string? question, int? district, RoadClass? road, IFormFile? photo, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(question) || question.Length > 500) return BadRequest();
        byte[]? image = null;
        if (photo != null)
        {
            if (photo.Length is < 3 or > 2_000_000) return BadRequest();
            using var stream = new MemoryStream();
            await photo.CopyToAsync(stream, ct);
            image = stream.ToArray();
            if (image[0] != 255 || image[1] != 216 || image[2] != 255) return BadRequest();
        }
        return Json(await assistant.Suggest(question, district, road, image, ct));
    }
}
