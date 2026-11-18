using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;

namespace UrbanIssue.Web.Controllers;

/// <summary>Small JSON endpoints used by forms and filters.</summary>
[AllowAnonymous]
public class LookupController(AppDbContext db) : Controller
{
    private static readonly StringComparer TurkishOrder = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: false);

    /// <summary>Districts of a city, sorted in Turkish alphabetical order. Public: the Explore filter needs it too.</summary>
    [HttpGet]
    public async Task<IActionResult> Districts(int cityId, CancellationToken ct)
    {
        var districts = await db.Districts.AsNoTracking()
            .Where(d => d.CityId == cityId)
            .Select(d => new { id = d.Id, name = d.Name })
            .ToListAsync(ct);
        return Json(districts.OrderBy(d => d.name, TurkishOrder));
    }
}
