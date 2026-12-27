using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Controllers;

/// <summary>Preferences of the citizen: district notifications, nearby alerts, language, password and assistant history.</summary>
[Authorize(Roles = AppRoles.Citizen)]
public class SettingsController(CityService city, PhotoStorageService photos, UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
        => View(await city.Board(User.GetUserId(), null, ct));

    [HttpPost, RequestSizeLimit(PhotoStorageService.MaxFileBytes + 100_000)]
    public async Task<IActionResult> Photo(IFormFile? photo, CancellationToken ct)
    {
        var saved = photo == null ? null : await photos.SaveAvatarAsync(photo, ct);
        if (saved is not { Succeeded: true })
        {
            this.SetToast("Settings_PhotoInvalid", "warn");
            return RedirectToAction(nameof(Index));
        }
        return await ReplacePhoto(saved.Path, "Settings_Saved");
    }

    [HttpPost]
    public Task<IActionResult> RemovePhoto() => ReplacePhoto(null, "Settings_Saved");

    private async Task<IActionResult> ReplacePhoto(string? path, string toast)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        var previous = user.PhotoPath;
        user.PhotoPath = path;
        if (!(await users.UpdateAsync(user)).Succeeded)
        {
            photos.Delete(path);
            return BadRequest();
        }
        photos.Delete(previous); // only files under uploads are deleted
        await signIn.RefreshSignInAsync(user); // the picture is a claim
        this.SetToast(toast);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Follow(int? district, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await city.Follow(User.GetUserId()!, district, ct)) return BadRequest();
        this.SetToast("Settings_Saved");
        return RedirectToAction(nameof(Index));
    }
}
