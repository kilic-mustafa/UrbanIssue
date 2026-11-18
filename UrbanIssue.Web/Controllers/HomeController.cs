using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Controllers;

public class HomeController(UserManager<ApplicationUser> userManager) : Controller
{
    public IActionResult Index() => View();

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
