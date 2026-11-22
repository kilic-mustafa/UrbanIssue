using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>Institution users: list, create with a temporary password, edit, reset the password, activate / deactivate.</summary>
public class InstitutionUsersController(
    AppDbContext db, InstitutionUserAdminService users, IStringLocalizer<SharedResource> L) : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking()
            .Where(u => u.InstitutionId != null)
            .OrderBy(u => u.Institution!.Name).ThenBy(u => u.FullName)
            .Select(u => new InstitutionUserListItem(u.Id, u.FullName, u.Email!, u.Institution!.Name, u.CreatedAt, u.IsActive));
        return View(new InstitutionUserListViewModel { Users = await PagedList<InstitutionUserListItem>.CreateAsync(query, page, ct) });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? institutionId, string? returnUrl, CancellationToken ct = default)
        => View(new InstitutionUserCreateViewModel
        {
            InstitutionId = institutionId,
            ReturnUrl = returnUrl,
            Institutions = await db.InstitutionOptionsAsync(institutionId, ct: ct)
        });

    [HttpPost]
    public async Task<IActionResult> Create(InstitutionUserCreateViewModel model, CancellationToken ct = default)
    {
        model.Institutions = await db.InstitutionOptionsAsync(model.InstitutionId, ct: ct);
        if (!ModelState.IsValid) return View(model);

        var result = await users.CreateAsync(model.FullName, model.Email, model.InstitutionId!.Value, model.TemporaryPassword, ct);
        if (!result.Succeeded)
        {
            AddErrors(result, nameof(model.Email), nameof(model.TemporaryPassword), nameof(model.InstitutionId));
            return View(model);
        }

        this.SetToast("Common_Saved");
        return RedirectToLocalOr(model.ReturnUrl, nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] string id, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user is null) return NotFound();

        return View(new InstitutionUserEditViewModel
        {
            Id = user.Id,
            Email = user.Email!,
            FullName = user.FullName,
            InstitutionId = user.InstitutionId,
            Institutions = await db.InstitutionOptionsAsync(user.InstitutionId, user.InstitutionId, ct)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] string id, InstitutionUserEditViewModel model, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user is null) return NotFound();

        model.Id = user.Id;
        model.Email = user.Email!;
        model.Institutions = await db.InstitutionOptionsAsync(model.InstitutionId, user.InstitutionId, ct);
        if (!ModelState.IsValid) return View(model);

        var result = await users.UpdateAsync(id, model.FullName, model.InstitutionId!.Value, ct);
        if (result.Status == UserSaveStatus.NotFound) return NotFound();
        if (!result.Succeeded)
        {
            AddErrors(result, string.Empty, string.Empty, nameof(model.InstitutionId));
            return View(model);
        }

        this.SetToast("Common_Saved");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword([FromRoute] string id, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        return user is null ? NotFound() : View(new ResetPasswordViewModel { Id = user.Id, FullName = user.FullName, Email = user.Email! });
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword([FromRoute] string id, ResetPasswordViewModel model, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user is null) return NotFound();

        model.Id = user.Id;
        model.FullName = user.FullName;
        model.Email = user.Email!;
        if (!ModelState.IsValid) return View(model);

        var result = await users.ResetPasswordAsync(id, model.NewPassword, ct);
        if (result.Status == UserSaveStatus.NotFound) return NotFound();
        if (!result.Succeeded)
        {
            AddErrors(result, string.Empty, nameof(model.NewPassword), string.Empty);
            return View(model);
        }

        this.SetToast("Admin_PasswordReset");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Toggle([FromRoute] string id, bool active, string? returnUrl, CancellationToken ct = default)
    {
        var result = await users.SetActiveAsync(id, active, ct);
        if (result.Status == UserSaveStatus.NotFound) return NotFound();

        this.SetToast(active ? "Admin_Activated" : "Admin_UserDeactivated", "info");
        return RedirectToLocalOr(returnUrl, nameof(Index));
    }

    /// <summary>Only users with an institution (the service checks the role again).</summary>
    private Task<ApplicationUser?> FindAsync(string id, CancellationToken ct)
        => db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && u.InstitutionId != null, ct);

    /// <summary>Puts service errors on the field they belong to. E-mail errors go to the e-mail field, password errors to the password field.</summary>
    private void AddErrors(UserSaveResult result, string emailField, string passwordField, string institutionField)
    {
        if (result.Status == UserSaveStatus.InstitutionInvalid)
        {
            ModelState.AddModelError(institutionField, L["Validation_Invalid"]);
            return;
        }

        if (result.Errors.Count == 0)
        {
            ModelState.AddModelError(string.Empty, L["Identity_Default"]);
            return;
        }

        foreach (var error in result.Errors)
        {
            var field = error.Code.StartsWith("Password", StringComparison.Ordinal) ? passwordField
                : error.Code is "DuplicateEmail" or "DuplicateUserName" or "InvalidEmail" or "InvalidUserName" ? emailField
                : string.Empty;
            ModelState.AddModelError(field, error.Description);
        }
    }
}
