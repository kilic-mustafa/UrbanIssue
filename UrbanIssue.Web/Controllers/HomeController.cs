using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Home;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Controllers;

public class HomeController(UserManager<ApplicationUser> userManager, AppDbContext db, ExploreService explore) : Controller
{
    /// <summary>Landing page: counters and the most recently solved public incident for the phone mock-up.</summary>
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var english = CultureHelper.IsEnglish;
        var showcase = await db.Incidents.AsNoTracking()
            .Where(i => i.IsPublic && i.Status == IncidentStatus.Solved
                        && i.Photos.Any(p => p.Type == PhotoType.Before) && i.Photos.Any(p => p.Type == PhotoType.After))
            .OrderByDescending(i => i.SolvedAt).ThenByDescending(i => i.Id)
            .Select(i => new
            {
                i.Id, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, District = i.District.Name,
                Institution = i.Institution != null ? i.Institution.Name : null,
                Before = i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).First(),
                After = i.Photos.Where(p => p.Type == PhotoType.After).OrderBy(p => p.Id).Select(p => p.FilePath).First()
            })
            .FirstOrDefaultAsync(ct);

        var recent = await explore.GetRecentSolvedAsync(3, User.GetUserId(), ct);
        return View(new HomeViewModel
        {
            Recent = recent.Select(c => c.ToViewModel(Url.Action("Details", "Explore", new { id = c.Id })!)).ToList(),
            TotalReports = await db.Incidents.CountAsync(ct),
            SolvedReports = await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Solved, ct),
            ActiveInstitutions = await db.Institutions.CountAsync(i => i.IsActive, ct),
            Showcase = showcase is null ? null
                : new HomeShowcase(showcase.Id, english ? showcase.NameEn : showcase.NameTr, showcase.Icon, showcase.District, showcase.Institution, showcase.Before, showcase.After)
        });
    }

    // Built in task M4
    public IActionResult Faq() => this.ComingSoon("Nav_Faq");

    // Built in task M4
    public IActionResult Contact() => this.ComingSoon("Nav_Contact");

    /// <summary>Sets the language cookie. A signed-in user's preferred language is saved too.</summary>
    [HttpPost]
    public async Task<IActionResult> SetLanguage(string culture, string? returnUrl)
    {
        var language = CultureHelper.NormalizeLanguage(culture);
        CultureHelper.SetCultureCookie(Response, language);

        var user = User.Identity?.IsAuthenticated == true ? await userManager.GetUserAsync(User) : null;
        if (user is not null && user.PreferredLanguage != language)
        {
            user.PreferredLanguage = language;
            await userManager.UpdateAsync(user);
        }

        return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }

    /// <summary>Unhandled exceptions (non-development environments).</summary>
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View("~/Views/Shared/StatusPage.cshtml", new StatusPageViewModel(500));
    }

    /// <summary>Re-executed by the status code middleware for 403 and 404 (and other empty error responses).</summary>
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [ActionName("StatusCode")]
    public IActionResult ShowStatusCode(int code)
    {
        var page = code is 403 or 404 ? code : 500;
        return View("~/Views/Shared/StatusPage.cshtml", new StatusPageViewModel(page));
    }
}
