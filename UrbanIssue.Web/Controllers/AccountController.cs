using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.ViewModels.Account;

namespace UrbanIssue.Web.Controllers;

public class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IStringLocalizer<SharedResource> localizer,
    IConfiguration config,
    IWebHostEnvironment env) : Controller
{
    private enum SignInOutcome { Success, Invalid, LockedOut, Inactive }

    // ---------------- Login ----------------

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(User.GetHomePath());
        return View(BuildLoginPage(new LoginViewModel { ReturnUrl = returnUrl }));
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(BuildLoginPage(model));

        var outcome = await TrySignInAsync(model.Email, model.Password, model.RememberMe);
        if (outcome.Result != SignInOutcome.Success)
        {
            ModelState.AddModelError(string.Empty, localizer[outcome.Result switch
            {
                SignInOutcome.LockedOut => "Auth_LockedOut",
                SignInOutcome.Inactive => "Auth_Inactive",
                _ => "Auth_Invalid"
            }]);
            model.Password = string.Empty;
            return View(BuildLoginPage(model));
        }

        return await RedirectAfterLoginAsync(outcome.User!, model.ReturnUrl);
    }

    /// <summary>Development only: signs in one of the seeded sample accounts with the demo password (PROJECT_PLAN 8.0).</summary>
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> DevLogin(string email)
    {
        var accounts = GetDevAccounts();
        if (!IsDevLoginEnabled() || accounts.All(a => !string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            return NotFound();
        }

        var outcome = await TrySignInAsync(email, config["Seed:DemoPassword"]!, rememberMe: false);
        if (outcome.Result != SignInOutcome.Success)
        {
            // The demo admin has its own password (Seed:AdminPassword)
            if (string.Equals(email, config["Seed:AdminEmail"], StringComparison.OrdinalIgnoreCase))
            {
                outcome = await TrySignInAsync(email, config["Seed:AdminPassword"] ?? string.Empty, rememberMe: false);
            }
        }
        if (outcome.Result != SignInOutcome.Success)
        {
            ModelState.AddModelError(string.Empty, localizer["Auth_Invalid"]);
            return View("Login", BuildLoginPage(new LoginViewModel()));
        }
        return await RedirectAfterLoginAsync(outcome.User!, null);
    }

    // ---------------- Register (citizens only) ----------------

    [HttpGet, AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(User.GetHomePath());
        return View(new RegisterViewModel());
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!model.AcceptKvkk)
        {
            ModelState.AddModelError(nameof(model.AcceptKvkk), localizer["Validation_Kvkk"]);
        }
        if (!ModelState.IsValid) return View(ClearPasswords(model));

        // Role, institution and active state are never taken from the request.
        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            PreferredLanguage = CultureHelper.CurrentLanguage,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var created = await userManager.CreateAsync(user, model.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
            {
                var field = error.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)
                    or nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName)
                    ? nameof(model.Email)
                    : error.Code.StartsWith("Password", StringComparison.Ordinal) ? nameof(model.Password) : string.Empty;
                ModelState.AddModelError(field, error.Description);
            }
            return View(ClearPasswords(model));
        }

        var inRole = await userManager.AddToRoleAsync(user, AppRoles.Citizen);
        if (!inRole.Succeeded)
        {
            await userManager.DeleteAsync(user);
            ModelState.AddModelError(string.Empty, localizer["Identity_Default"]);
            return View(ClearPasswords(model));
        }

        await signInManager.SignInAsync(user, isPersistent: true);
        this.SetToast(localizer["Auth_Registered"]);
        return RedirectToAction("Create", "Incidents");
    }

    // ---------------- Logout and access denied ----------------

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        this.SetToast(localizer["Auth_LoggedOut"], "info");
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("~/Views/Shared/StatusPage.cshtml", new ViewModels.Shared.StatusPageViewModel(403));
    }

    // ---------------- Helpers ----------------

    private async Task<(SignInOutcome Result, ApplicationUser? User)> TrySignInAsync(string email, string password, bool rememberMe)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null) return (SignInOutcome.Invalid, null);

        // Counts wrong attempts and locks the account after 5 of them.
        var check = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (check.IsLockedOut) return (SignInOutcome.LockedOut, null);
        if (!check.Succeeded) return (SignInOutcome.Invalid, null);

        // The inactive message is shown only after the correct password, so it does not reveal accounts.
        if (!user.IsActive) return (SignInOutcome.Inactive, null);

        await signInManager.SignInAsync(user, rememberMe);
        return (SignInOutcome.Success, user);
    }

    private async Task<IActionResult> RedirectAfterLoginAsync(ApplicationUser user, string? returnUrl)
    {
        CultureHelper.SetCultureCookie(Response, user.PreferredLanguage);
        var roles = await userManager.GetRolesAsync(user);
        this.SetToast(localizer.Named("Auth_Welcome", new { name = user.FullName.Split(' ')[0] }));

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && !returnUrl.StartsWith("/Account/", StringComparison.OrdinalIgnoreCase))
        {
            return LocalRedirect(returnUrl);
        }
        return LocalRedirect(roles.Contains(AppRoles.SuperAdmin) ? "/Admin"
            : roles.Contains(AppRoles.InstitutionUser) ? "/Institution"
            : "/Incidents");
    }

    private static RegisterViewModel ClearPasswords(RegisterViewModel model)
    {
        model.Password = string.Empty;
        model.ConfirmPassword = string.Empty;
        return model;
    }

    private bool IsDevLoginEnabled()
        => env.IsDevelopment() && config.GetValue<bool>("Seed:DemoData") && !string.IsNullOrWhiteSpace(config["Seed:DemoPassword"]);

    private LoginViewModel BuildLoginPage(LoginViewModel form)
    {
        form.DevAccounts = IsDevLoginEnabled() ? GetDevAccounts() : [];
        return form;
    }

    /// <summary>Sample accounts offered by the development login panel: one citizen, one institution user and the administrator.</summary>
    private List<DevLoginAccountViewModel> GetDevAccounts()
    {
        var accounts = new List<DevLoginAccountViewModel>();
        if (!IsDevLoginEnabled()) return accounts;

        var demo = DemoDataFile.Load(env.ContentRootPath);
        var citizen = demo.Users.First(u => u.Role == AppRoles.Citizen);
        var institutionUser = demo.Users.First(u => u.Role == AppRoles.InstitutionUser);
        var institutionName = demo.Institutions.FirstOrDefault(i => i.Key == institutionUser.Institution)?.Name;

        accounts.Add(new DevLoginAccountViewModel(citizen.Email, "Role_Citizen", "bi-person", "blue", null));
        accounts.Add(new DevLoginAccountViewModel(institutionUser.Email, "Role_InstitutionUser", "bi-buildings", "mint", institutionName));
        var adminEmail = config["Seed:AdminEmail"];
        if (!string.IsNullOrWhiteSpace(adminEmail))
        {
            accounts.Add(new DevLoginAccountViewModel(adminEmail, "Role_SuperAdmin", "bi-shield-lock", "violet", null));
        }
        return accounts;
    }
}
