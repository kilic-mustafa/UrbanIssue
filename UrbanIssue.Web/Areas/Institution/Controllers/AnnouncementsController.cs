using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Areas.Institution.Controllers;

public class AnnouncementsController(CityService city, AppDbContext db) : InstitutionBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
        => View(await city.Board(null, CurrentInstitutionId, ct));

    [HttpPost]
    public async Task<IActionResult> Publish(int? district, string? title, string? body, int hours, CancellationToken ct, string? titleEn, string? bodyEn)
    {
        if (!ModelState.IsValid || !await city.Publish(CurrentInstitutionId, district, title, body, hours, ct, titleEn, bodyEn))
        {
            var halfEnglish = string.IsNullOrWhiteSpace(titleEn) != string.IsNullOrWhiteSpace(bodyEn);
            ModelState.AddModelError("", halfEnglish ? "City_InvalidEnglish" : "City_Invalid");
            return View("Index", await city.Board(null, CurrentInstitutionId, ct));
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Withdraw(int id, CancellationToken ct)
    {
        var changed = await db.Announcements.Where(a => a.Id == id && a.InstitutionId == CurrentInstitutionId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Withdrawn, true), ct);
        if (changed == 0) return NotFound();
        return RedirectToAction(nameof(Index));
    }
}
