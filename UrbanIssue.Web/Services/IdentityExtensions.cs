using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Services;

/// <summary>Adds the institution and the full name to the claims at sign in (PROJECT_PLAN 6.7).</summary>
public class AppUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));
        if (user.PhotoPath is { } photo) identity.AddClaim(new Claim(AppClaimTypes.Photo, photo));
        if (user.InstitutionId is int institutionId)
        {
            identity.AddClaim(new Claim(AppClaimTypes.InstitutionId, institutionId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        return identity;
    }
}

/// <summary>Signs out open sessions of users who were deactivated (checked at every security stamp validation).</summary>
public class AppSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<ApplicationUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var user = await base.ValidateSecurityStampAsync(principal);
        return user is { IsActive: false } ? null : user;
    }
}

/// <summary>Password must contain at least one letter (the digit rule comes from Identity options).</summary>
public class LetterRequiredPasswordValidator(IStringLocalizer<SharedResource> localizer) : IPasswordValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        if (!string.IsNullOrEmpty(password) && password.Any(char.IsLetter)) return Task.FromResult(IdentityResult.Success);
        return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "PasswordRequiresLetter", Description = localizer["Identity_PasswordRequiresLetter"] }));
    }
}

/// <summary>Identity error messages in the current language (keys: Identity_*).</summary>
public class LocalizedIdentityErrorDescriber(IStringLocalizer<SharedResource> localizer) : IdentityErrorDescriber
{
    private IdentityError Error(string code, string key, params object[] args)
        => new() { Code = code, Description = localizer[key, args] };

    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Identity_Default");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Validation_EmailTaken");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Validation_EmailTaken");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Validation_Email");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "Validation_Email");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Identity_PasswordMismatch");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), "Identity_PasswordTooShort", length);
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Identity_PasswordRequiresDigit");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Identity_PasswordRequiresLetter");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Identity_PasswordRequiresLetter");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Identity_PasswordTooWeak");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), "Identity_PasswordTooWeak");
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Identity_Default");
    public override IdentityError UserLockoutNotEnabled() => Error(nameof(UserLockoutNotEnabled), "Identity_Default");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Identity_Default");
    public override IdentityError RecoveryCodeRedemptionFailed() => Error(nameof(RecoveryCodeRedemptionFailed), "Identity_Default");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Identity_Default");
    public override IdentityError LoginAlreadyAssociated() => Error(nameof(LoginAlreadyAssociated), "Identity_Default");
    public override IdentityError UserAlreadyInRole(string role) => Error(nameof(UserAlreadyInRole), "Identity_Default");
    public override IdentityError UserNotInRole(string role) => Error(nameof(UserNotInRole), "Identity_Default");
    public override IdentityError InvalidRoleName(string? role) => Error(nameof(InvalidRoleName), "Identity_Default");
    public override IdentityError DuplicateRoleName(string role) => Error(nameof(DuplicateRoleName), "Identity_Default");
}
