using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

public record AnnouncementsPage(List<Announcement> Notices, List<District> Districts, List<Institution> Institutions,
    int? District, int? Institution);

public class AnnouncementsController(CityService city, AppDbContext db, TimeProvider time) : Controller
{
    /// <summary>The notices of the institutions, newest first; a citizen's own district comes on top.
    /// A district filter keeps the notices for the whole city, because they concern that district too.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(int? district, int? institution, CancellationToken ct)
    {
        var board = await city.Board(User.GetUserId(), null, ct);
        var publishers = board.Notices.Select(n => n.Institution).DistinctBy(i => i.Id).OrderBy(i => i.Name).ToList();
        var shown = board.Notices
            .Where(n => district == null || n.DistrictId == null || n.DistrictId == district)
            .Where(n => institution == null || n.InstitutionId == institution)
            .ToList();
        return View(new AnnouncementsPage(shown, board.Districts, publishers, district, institution));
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
