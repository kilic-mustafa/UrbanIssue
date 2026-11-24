using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.ViewModels.Incidents;

namespace UrbanIssue.Web.Services;

/// <summary>
/// Builds the detail page model of an incident for its owner (own page, PROJECT_PLAN 6.7) or for everybody (public page, 6.4).
/// The two views share one layout; they differ in who may open the incident, whether the institution notes are shown and the viewer's own flags.
/// </summary>
public class IncidentDetailsService(AppDbContext db, IStringLocalizer<SharedResource> localizer)
{
    private static readonly IncidentStatus[] Open = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    /// <summary>The own page. Null when the incident is not the citizen's own (a 404).</summary>
    public async Task<IncidentDetailsViewModel?> GetOwnAsync(int id, string userId, CancellationToken ct = default)
    {
        var incident = await LoadAsync(i => i.Id == id && i.CitizenId == userId, ct);
        if (incident is null) return null;

        var model = await BuildAsync(incident, userId, ownerView: true, ct);
        model.CanMessage = incident.InstitutionId != null
            && (Open.Contains(incident.Status) || await db.Messages.AnyAsync(m => m.IncidentId == incident.Id, ct));
        return model;
    }

    /// <summary>The public page of a public incident (any status, rejected ones too). Null for a private or unknown incident (a 404).</summary>
    public async Task<IncidentDetailsViewModel?> GetPublicAsync(int id, string? viewerId, CancellationToken ct = default)
    {
        var incident = await LoadAsync(i => i.Id == id && i.IsPublic, ct);
        return incident is null ? null : await BuildAsync(incident, viewerId, ownerView: false, ct);
    }

    private Task<Incident?> LoadAsync(System.Linq.Expressions.Expression<Func<Incident, bool>> filter, CancellationToken ct) =>
        db.Incidents.AsNoTracking().AsSplitQuery()
            .Include(i => i.Category).Include(i => i.Institution).Include(i => i.Photos).Include(i => i.Citizen)
            .Include(i => i.History).ThenInclude(h => h.User).ThenInclude(u => u.Institution)
            .Include(i => i.History).ThenInclude(h => h.FromInstitution)
            .Include(i => i.History).ThenInclude(h => h.ToInstitution)
            .Include(i => i.Comments).ThenInclude(c => c.User)
            .FirstOrDefaultAsync(filter, ct);

    private async Task<IncidentDetailsViewModel> BuildAsync(Incident incident, string? viewerId, bool ownerView, CancellationToken ct)
    {
        var photos = incident.Photos.OrderBy(p => p.Id).ToList();
        return new IncidentDetailsViewModel
        {
            Id = incident.Id,
            Status = incident.Status,
            IsPublic = incident.IsPublic,
            CategoryName = StatusHelper.CategoryName(incident.Category),
            CategoryIcon = incident.Category.Icon,
            CategoryTone = incident.Category.ColorKey,
            Description = incident.Description,
            Address = incident.Address,
            Latitude = incident.Latitude,
            Longitude = incident.Longitude,
            CreatedAt = incident.CreatedAt,
            UpdatedAt = incident.UpdatedAt,
            // the short name only ("Ad S."): neither e-mail nor phone is ever shown (6.4)
            ReporterName = StatusHelper.ShortName(incident.Citizen.FullName),
            IsOwner = viewerId is not null && incident.CitizenId == viewerId,
            Rating = ownerView ? incident.Rating : null,
            FeedbackComment = ownerView ? incident.FeedbackComment : null,
            InstitutionId = incident.InstitutionId,
            InstitutionName = incident.Institution?.Name,
            InstitutionLogoPath = incident.Institution?.LogoPath,
            Photos = photos.Where(p => p.Type == PhotoType.Before).Concat(photos.Where(p => p.Type == PhotoType.After))
                .Select(p => new DetailPhoto(p.FilePath, p.Type == PhotoType.After)).ToList(),
            // the institution's notes belong to the owner; the public sees the steps only
            Timeline = TimelineBuilder.Build(incident, localizer, showNotes: ownerView),
            SupportCount = incident.IsPublic ? await db.Supports.CountAsync(x => x.IncidentId == incident.Id, ct) : 0,
            IsSupported = viewerId is not null && await db.Supports.AnyAsync(x => x.IncidentId == incident.Id && x.UserId == viewerId, ct),
            Comments = !incident.IsPublic ? [] : incident.Comments.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                .Select(c => new CommentItem(c.Id, StatusHelper.ShortName(c.User.FullName), c.UserId == incident.CitizenId, c.UserId == viewerId, c.Body, c.CreatedAt)).ToList()
        };
    }
}
