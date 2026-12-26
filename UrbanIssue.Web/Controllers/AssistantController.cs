using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

[Authorize(Roles = AppRoles.Citizen)]
public class AssistantController(UrbanAssistant assistant) : Controller
{
    [HttpPost, RequestSizeLimit(2_200_000)]
    public async Task<IActionResult> Ask(string? question, int? district, RoadClass? road, bool cloud,
        IFormFile? photo, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(question) || question.Length > 500) return BadRequest();
        byte[]? image = null;
        if (cloud && photo != null)
        {
            if (photo.Length is < 3 or > 2_000_000) return BadRequest();
            using var stream = new MemoryStream();
            await photo.CopyToAsync(stream, ct);
            image = stream.ToArray();
            if (image[0] != 255 || image[1] != 216 || image[2] != 255) return BadRequest();
        }
        return Json(await assistant.Answer(User.GetUserId()!, question, district, road, cloud, image, ct));
    }
}
