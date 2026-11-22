using Microsoft.EntityFrameworkCore;
using Npgsql;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Services;

public enum InstitutionSaveStatus
{
    Ok,
    NotFound,
    NameTaken,
    LogoTooLarge,
    LogoInvalidType
}

public record InstitutionInput(string Name, string? Description, string? ContactEmail, string? ContactPhone);

public record InstitutionSaveResult(InstitutionSaveStatus Status, int? Id = null)
{
    public bool Succeeded => Status == InstitutionSaveStatus.Ok;
}

/// <summary>
/// Admin side of institutions (PROJECT_PLAN 7.3, 6.8): create, edit, activate / deactivate and the logo.
/// Institutions are never deleted. The logo file is saved first and the old one is removed only after the database
/// update succeeded, so a failed save never loses the current logo.
/// </summary>
public class InstitutionAdminService(AppDbContext db, PhotoStorageService photos, TimeProvider time)
{
    /// <param name="id">Null creates a new institution.</param>
    /// <param name="logo">A new logo; replaces the current one.</param>
    /// <param name="removeLogo">Clears the logo when no new file is given.</param>
    public async Task<InstitutionSaveResult> SaveAsync(
        int? id, InstitutionInput input, IFormFile? logo, bool removeLogo, CancellationToken ct = default)
    {
        var name = input.Name.Trim();

        // Names are compared ignoring case (invariant, so Turkish I/İ cannot cause surprises). The unique index is the last line of defense.
        var names = await db.Institutions.AsNoTracking().Select(i => new { i.Id, i.Name }).ToListAsync(ct);
        if (names.Any(n => n.Id != id && string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return new InstitutionSaveResult(InstitutionSaveStatus.NameTaken);
        }

        Institution institution;
        if (id is null)
        {
            institution = new Institution { CreatedAt = time.GetUtcNow().UtcDateTime };
            db.Institutions.Add(institution);
        }
        else
        {
            var existing = await db.Institutions.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (existing is null) return new InstitutionSaveResult(InstitutionSaveStatus.NotFound);
            institution = existing;
        }

        var oldLogo = institution.LogoPath;
        string? newLogo = null;
        if (logo is not null)
        {
            var saved = await photos.SaveLogoAsync(logo, ct);
            if (!saved.Succeeded)
            {
                if (id is null) db.Institutions.Remove(institution);
                return new InstitutionSaveResult(saved.Result == PhotoValidationResult.TooLarge
                    ? InstitutionSaveStatus.LogoTooLarge
                    : InstitutionSaveStatus.LogoInvalidType);
            }
            newLogo = saved.Path;
            institution.LogoPath = newLogo;
        }
        else if (removeLogo)
        {
            institution.LogoPath = null;
        }

        institution.Name = name;
        institution.Description = Clean(input.Description);
        institution.ContactEmail = Clean(input.ContactEmail);
        institution.ContactPhone = Clean(input.ContactPhone);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            photos.Delete(newLogo);
            if (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return new InstitutionSaveResult(InstitutionSaveStatus.NameTaken);
            }
            throw;
        }

        if (oldLogo != institution.LogoPath) photos.Delete(oldLogo);
        return new InstitutionSaveResult(InstitutionSaveStatus.Ok, institution.Id);
    }

    /// <summary>Activates or deactivates an institution. Routing skips inactive institutions. Returns false when it does not exist.</summary>
    public async Task<bool> SetActiveAsync(int id, bool active, CancellationToken ct = default)
    {
        var institution = await db.Institutions.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (institution is null) return false;
        institution.IsActive = active;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
