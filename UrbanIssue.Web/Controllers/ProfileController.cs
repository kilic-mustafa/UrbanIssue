using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.ViewModels.Profile;

namespace UrbanIssue.Web.Controllers;

/// <summary>Profile and password for every signed-in role (citizens use the public layout, panel users the panel layout).</summary>
[Authorize]
public class ProfileController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    AppDbContext db,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        return View(await BuildModelAsync(user, new ProfileViewModel { FullName = user.FullName, PhoneNumber = user.PhoneNumber, Language = user.PreferredLanguage }));
    }

    [HttpPost]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (!ModelState.IsValid) return View(await BuildModelAsync(user, model));

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        user.PreferredLanguage = CultureHelper.NormalizeLanguage(model.Language);

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(await BuildModelAsync(user, model));
        }

        await signInManager.RefreshSignInAsync(user); // the full name is a claim
        CultureHelper.SetCultureCookie(Response, user.PreferredLanguage);
        this.SetToast(localizer["Profile_Saved"]);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(Clear(model));

        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                var field = error.Code == nameof(IdentityErrorDescriber.PasswordMismatch) ? nameof(model.CurrentPassword)
                    : error.Code.StartsWith("Password", StringComparison.Ordinal) ? nameof(model.NewPassword) : string.Empty;
                ModelState.AddModelError(field, error.Description);
            }
            return View(Clear(model));
        }

        await signInManager.RefreshSignInAsync(user);
        this.SetToast(localizer["Password_Changed"]);
        return RedirectToAction(nameof(ChangePassword));
    }

    private async Task<ProfileViewModel> BuildModelAsync(ApplicationUser user, ProfileViewModel model)
    {
        model.Email = user.Email ?? string.Empty;
        model.CreatedAt = user.CreatedAt;
        model.Role = User.IsInRole(AppRoles.SuperAdmin) ? AppRoles.SuperAdmin
            : User.IsInRole(AppRoles.InstitutionUser) ? AppRoles.InstitutionUser : AppRoles.Citizen;

        if (user.InstitutionId is int institutionId)
        {
            model.InstitutionName = await db.Institutions.Where(i => i.Id == institutionId).Select(i => i.Name).FirstOrDefaultAsync();
        }
        if (model.Role == AppRoles.Citizen)
        {
            model.ReportCount = await db.Incidents.CountAsync(i => i.CitizenId == user.Id);
            model.SolvedCount = await db.Incidents.CountAsync(i => i.CitizenId == user.Id && i.Status == IncidentStatus.Solved);
        }
        return model;
    }

    private static ChangePasswordViewModel Clear(ChangePasswordViewModel model)
    {
        model.CurrentPassword = model.NewPassword = model.ConfirmPassword = string.Empty;
        return model;
    }
}
