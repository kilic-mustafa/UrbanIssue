using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

public class AnnouncementsController(CityService city, AppDbContext db, TimeProvider time) : Controller
{
    [Authorize(Roles = AppRoles.Citizen), HttpPost]
    public async Task<IActionResult> Follow(int? district, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await city.Follow(User.GetUserId()!, district, ct)) return BadRequest();
        return LocalRedirect("/#city");
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var item = await db.Announcements.Include(a => a.Institution).Include(a => a.District)
            .FirstOrDefaultAsync(a => a.Id == id && a.Institution.IsActive, ct);
        if (item == null) return NotFound();
        ViewBag.Closed = item.Withdrawn || item.EndsAt <= time.GetUtcNow().UtcDateTime;
        return View(item);
    }
}
