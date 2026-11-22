using Microsoft.AspNetCore.Identity;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Services;

/// <summary>
/// The account actions an admin can do on any managed user (institution users and citizens): set a new password and
/// activate / deactivate. Both end the open sessions of the user (new security stamp).
/// </summary>
internal static class UserAccountActions
{
    /// <summary>
    /// The new password is validated first; then the hash, the lockout and the security stamp are changed with one update,
    /// so a rejected password changes nothing and open sessions end.
    /// </summary>
    public static async Task<UserSaveResult> ResetPasswordAsync(UserManager<ApplicationUser> users, ApplicationUser user, string newPassword)
    {
        var errors = new List<IdentityError>();
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, newPassword);
            if (!result.Succeeded) errors.AddRange(result.Errors);
        }
        if (errors.Count > 0) return new UserSaveResult(UserSaveStatus.Failed, errors);

        user.PasswordHash = users.PasswordHasher.HashPassword(user, newPassword);
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        user.SecurityStamp = Guid.NewGuid().ToString("D");

        return await SaveAsync(users, user);
    }

    /// <summary>A deactivated user cannot sign in and open sessions end (new security stamp).</summary>
    public static async Task<UserSaveResult> SetActiveAsync(UserManager<ApplicationUser> users, ApplicationUser user, bool active)
    {
        user.IsActive = active;
        user.SecurityStamp = Guid.NewGuid().ToString("D");
        return await SaveAsync(users, user);
    }

    private static async Task<UserSaveResult> SaveAsync(UserManager<ApplicationUser> users, ApplicationUser user)
    {
        var updated = await users.UpdateAsync(user);
        return updated.Succeeded ? UserSaveResult.Ok(user.Id) : new UserSaveResult(UserSaveStatus.Failed, updated.Errors.ToList());
    }
}
