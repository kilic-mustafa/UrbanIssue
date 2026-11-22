using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public enum UserSaveStatus
{
    Ok,
    NotFound,
    InstitutionInvalid,
    Failed
}

/// <summary>Result of an institution user operation. <see cref="Errors"/> holds the (localized) Identity errors when it failed.</summary>
public record UserSaveResult(UserSaveStatus Status, IReadOnlyList<IdentityError> Errors, string? UserId = null)
{
    public bool Succeeded => Status == UserSaveStatus.Ok;

    public static UserSaveResult Ok(string? userId = null) => new(UserSaveStatus.Ok, [], userId);
    public static UserSaveResult Fail(UserSaveStatus status) => new(status, []);
}

/// <summary>
/// Admin side of institution users (PROJECT_PLAN 7.3, 2): create with a temporary password, edit, reset the password,
/// activate / deactivate. Only users in the InstitutionUser role are touched here, whatever id is sent.
/// Every change that must take effect in open sessions (institution, password, active flag) renews the security stamp.
/// </summary>
public class InstitutionUserAdminService(UserManager<ApplicationUser> users, AppDbContext db, TimeProvider time)
{
    public async Task<UserSaveResult> CreateAsync(
        string fullName, string email, int institutionId, string temporaryPassword, CancellationToken ct = default)
    {
        if (!await db.Institutions.AnyAsync(i => i.Id == institutionId && i.IsActive, ct))
        {
            return UserSaveResult.Fail(UserSaveStatus.InstitutionInvalid);
        }

        var cleanEmail = email.Trim();
        var user = new ApplicationUser
        {
            UserName = cleanEmail,
            Email = cleanEmail,
            EmailConfirmed = true,
            FullName = fullName.Trim(),
            InstitutionId = institutionId,
            PreferredLanguage = "tr",
            IsActive = true,
            CreatedAt = time.GetUtcNow().UtcDateTime
        };

        var created = await users.CreateAsync(user, temporaryPassword);
        if (!created.Succeeded) return new UserSaveResult(UserSaveStatus.Failed, created.Errors.ToList());

        var inRole = await users.AddToRoleAsync(user, AppRoles.InstitutionUser);
        if (!inRole.Succeeded)
        {
            await users.DeleteAsync(user); // never leave a user without a role behind
            return new UserSaveResult(UserSaveStatus.Failed, inRole.Errors.ToList());
        }

        return UserSaveResult.Ok(user.Id);
    }

    public async Task<UserSaveResult> UpdateAsync(string userId, string fullName, int institutionId, CancellationToken ct = default)
    {
        var user = await FindInstitutionUserAsync(userId, ct);
        if (user is null) return UserSaveResult.Fail(UserSaveStatus.NotFound);

        var institutionChanged = user.InstitutionId != institutionId;
        if (institutionChanged && !await db.Institutions.AnyAsync(i => i.Id == institutionId && i.IsActive, ct))
        {
            return UserSaveResult.Fail(UserSaveStatus.InstitutionInvalid);
        }

        user.FullName = fullName.Trim();
        if (institutionChanged)
        {
            user.InstitutionId = institutionId;
            // The institution is a claim of the session: end open sessions so the old institution cannot be used any longer
            user.SecurityStamp = Guid.NewGuid().ToString("D");
        }

        var updated = await users.UpdateAsync(user);
        return updated.Succeeded ? UserSaveResult.Ok(user.Id) : new UserSaveResult(UserSaveStatus.Failed, updated.Errors.ToList());
    }

    /// <summary>
    /// Sets a new password. The new password is validated first; then the hash, the lockout and the security stamp are
    /// changed with one update, so a rejected password changes nothing and open sessions end.
    /// </summary>
    public async Task<UserSaveResult> ResetPasswordAsync(string userId, string newPassword, CancellationToken ct = default)
    {
        var user = await FindInstitutionUserAsync(userId, ct);
        if (user is null) return UserSaveResult.Fail(UserSaveStatus.NotFound);

        return await UserAccountActions.ResetPasswordAsync(users, user, newPassword);
    }

    /// <summary>A deactivated user cannot sign in and open sessions end (new security stamp).</summary>
    public async Task<UserSaveResult> SetActiveAsync(string userId, bool active, CancellationToken ct = default)
    {
        var user = await FindInstitutionUserAsync(userId, ct);
        if (user is null) return UserSaveResult.Fail(UserSaveStatus.NotFound);

        return await UserAccountActions.SetActiveAsync(users, user, active);
    }

    /// <summary>Finds a user only when it is an institution user (never a citizen or an admin).</summary>
    private async Task<ApplicationUser?> FindInstitutionUserAsync(string userId, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.InstitutionId != null, ct);
        return user is not null && await users.IsInRoleAsync(user, AppRoles.InstitutionUser) ? user : null;
    }
}
