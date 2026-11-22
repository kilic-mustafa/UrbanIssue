using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

/// <summary>
/// Admin side of citizens (PROJECT_PLAN 7.3): reset the password and activate / deactivate. Only users in the Citizen role are
/// touched here, whatever id is sent, so an institution user or an admin can never be changed through the citizen pages.
/// Both actions end the open sessions of the citizen.
/// </summary>
public class CitizenAdminService(UserManager<ApplicationUser> users, AppDbContext db)
{
    /// <summary>The users in the Citizen role (for lists and lookups).</summary>
    public IQueryable<ApplicationUser> Citizens()
        => from user in db.Users
           join userRole in db.UserRoles on user.Id equals userRole.UserId
           join role in db.Roles on userRole.RoleId equals role.Id
           where role.Name == AppRoles.Citizen
           select user;

    public Task<ApplicationUser?> FindAsync(string userId, CancellationToken ct = default)
        => Citizens().AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

    public async Task<UserSaveResult> ResetPasswordAsync(string userId, string newPassword, CancellationToken ct = default)
    {
        var user = await Citizens().FirstOrDefaultAsync(u => u.Id == userId, ct);
        return user is null ? UserSaveResult.Fail(UserSaveStatus.NotFound) : await UserAccountActions.ResetPasswordAsync(users, user, newPassword);
    }

    public async Task<UserSaveResult> SetActiveAsync(string userId, bool active, CancellationToken ct = default)
    {
        var user = await Citizens().FirstOrDefaultAsync(u => u.Id == userId, ct);
        return user is null ? UserSaveResult.Fail(UserSaveStatus.NotFound) : await UserAccountActions.SetActiveAsync(users, user, active);
    }
}
