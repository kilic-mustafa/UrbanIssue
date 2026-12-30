using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Services;

public enum CreateIncidentError
{
    None,
    CategoryNotFound,
    DescriptionInvalid,
    AddressInvalid,
    PlaceNotFound,
    OutsideServiceArea,
    NoPhoto,
    TooManyPhotos,
    PhotoInvalid
}

/// <summary>What the citizen filled in. <see cref="RoadClass"/> comes from the hidden field of the wizard (6.9).</summary>
public record NewIncident(
    int CategoryId, string Description, bool IsPublic, double Latitude, double Longitude, string Address,
    int CityId, int DistrictId, RoadClass? RoadClass, IReadOnlyList<IFormFile> Photos);

/// <summary><see cref="PhotoProblem"/> says what is wrong with the photo when <see cref="Error"/> is <see cref="CreateIncidentError.PhotoInvalid"/>.</summary>
public record CreateIncidentResult(Incident? Incident, CreateIncidentError Error, PhotoValidationResult? PhotoProblem = null)
{
    public bool Succeeded => Error == CreateIncidentError.None;
}

public enum SupportOutcome { Added, Removed, NotFound, Closed }

/// <summary>Result of the feedback of the owner (PROJECT_PLAN 6.6).</summary>
public enum FeedbackOutcome
{
    Saved,

    /// <summary>The incident does not exist or is not the citizen's (answered with 404).</summary>
    NotFound,

    /// <summary>Feedback is only for solved incidents.</summary>
    NotSolved,

    /// <summary>It can be given only once.</summary>
    AlreadyGiven,

    /// <summary>The rating is not between 1 and 5 or the comment is too long.</summary>
    Invalid
}

public record SupportResult(SupportOutcome Outcome, int Count)
{
    public bool Succeeded => Outcome is SupportOutcome.Added or SupportOutcome.Removed;
}

/// <summary>An open public incident close to a place, for the duplicate hint of the wizard (6.5.1).</summary>
public record NearbyIncident(int Id, string Description, string Address, int Meters, IncidentStatus Status, int SupportCount, string? CoverPhotoPath, bool IsSupported);

/// <summary>The rectangle that holds the city of the service area. Approximate: the database keeps no district borders (PROJECT_PLAN 6.9).</summary>
public record MapBounds(double MinLat, double MaxLat, double MinLng, double MaxLng)
{
    public static readonly MapBounds Manisa = new(38.05, 39.40, 27.20, 29.05);
    public bool Contains(double lat, double lng) => lat >= MinLat && lat <= MaxLat && lng >= MinLng && lng <= MaxLng;
}

/// <summary>
/// Citizen side: creating incidents, support and the duplicate hint (PROJECT_PLAN 4.3, 6.5.1).
/// Owner: Mustafa. Feedback is added in task M2.
/// </summary>
public class IncidentReportService(
    AppDbContext db,
    RoutingService routing,
    PhotoStorageService photos,
    IncidentHistoryService history,
    NotificationService notifications,
    IConfiguration configuration,
    TimeProvider time,
    TriageQueue triage)
{
    /// <summary>Characters of a description, spaces and line breaks not counted.</summary>
    public const int MaxDescriptionLength = 1000;

    /// <summary>Everything that is stored, spaces included.</summary>
    public const int MaxDescriptionStored = 3000;
    public const int MaxAddressLength = 300;
    public const int NearbyRadiusMeters = 150;
    public const int NearbyMaxResults = 3;
    public const int MaxFeedbackCommentLength = 500;

    private MapBounds Bounds => configuration.GetSection("Map:Bounds").Get<MapBounds>() ?? MapBounds.Manisa;

    // ---------------- create ----------------

    /// <summary>
    /// Validates everything, routes the report, stores the photos and saves the incident with its first history entry and the
    /// notifications in one SaveChanges. Nothing is stored when a rule fails; stored photos are removed when saving fails.
    /// </summary>
    public async Task<CreateIncidentResult> CreateAsync(string citizenId, NewIncident request, CancellationToken ct = default)
    {
        var description = request.Description?.Trim() ?? string.Empty;
        var address = request.Address?.Trim() ?? string.Empty;
        if (description.Length == 0 || description.Length > MaxDescriptionStored
            || description.Count(c => !char.IsWhiteSpace(c)) > MaxDescriptionLength) return Fail(CreateIncidentError.DescriptionInvalid);
        if (address.Length == 0 || address.Length > MaxAddressLength) return Fail(CreateIncidentError.AddressInvalid);

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive, ct)) return Fail(CreateIncidentError.CategoryNotFound);
        if (!await db.Districts.AnyAsync(d => d.Id == request.DistrictId && d.CityId == request.CityId, ct)) return Fail(CreateIncidentError.PlaceNotFound);
        if (!IsFinite(request.Latitude, request.Longitude) || !Bounds.Contains(request.Latitude, request.Longitude)) return Fail(CreateIncidentError.OutsideServiceArea);

        if (request.Photos.Count == 0) return Fail(CreateIncidentError.NoPhoto);
        if (request.Photos.Count > PhotoStorageService.MaxIncidentPhotos) return Fail(CreateIncidentError.TooManyPhotos);
        foreach (var photo in request.Photos)
        {
            var check = await photos.ValidateAsync(photo, ct);
            if (check != PhotoValidationResult.Ok) return new CreateIncidentResult(null, CreateIncidentError.PhotoInvalid, check);
        }

        var route = await routing.ResolveAsync(request.CategoryId, request.CityId, request.DistrictId, request.RoadClass, ct);
        var now = time.GetUtcNow().UtcDateTime;
        var incident = new Incident
        {
            CitizenId = citizenId,
            CategoryId = request.CategoryId,
            InstitutionId = route.InstitutionId,
            RoutedVia = route.Source,
            Description = description,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Address = address,
            CityId = request.CityId,
            DistrictId = request.DistrictId,
            RoadClass = request.RoadClass,
            IsPublic = request.IsPublic,
            Priority = IncidentTriage.RulePriority(description),
            Status = IncidentStatus.New,
            CreatedAt = now,
            UpdatedAt = now
        };

        var stored = new List<string>();
        try
        {
            foreach (var photo in request.Photos)
            {
                var saved = await photos.SaveIncidentPhotoAsync(photo, ct);
                if (!saved.Succeeded) throw new InvalidOperationException($"A validated photo could not be stored: {saved.Result}");
                stored.Add(saved.Path!);
                incident.Photos.Add(new IncidentPhoto { FilePath = saved.Path!, Type = PhotoType.Before, CreatedAt = now });
            }

            history.AddCreated(incident, citizenId, route.InstitutionId);

            // the institution is told; without one the administrators are (the "unassigned" queue)
            var recipients = route.InstitutionId is int institutionId
                ? await notifications.GetInstitutionUserIdsAsync(institutionId, ct)
                : await notifications.GetAdminUserIdsAsync(ct);
            notifications.Add(recipients, NotificationType.IncidentAssigned, incident, excludeUserId: citizenId);

            db.Incidents.Add(incident);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var path in stored) photos.Delete(path);
            throw;
        }

        triage.Add(incident.Id); // the AI looks at it in the background
        return new CreateIncidentResult(incident, CreateIncidentError.None);
    }

    private static CreateIncidentResult Fail(CreateIncidentError error) => new(null, error);

    private static bool IsFinite(double lat, double lng) => double.IsFinite(lat) && double.IsFinite(lng);

    // ---------------- support ----------------

    /// <summary>
    /// Gives or takes back a support (6.5): only for public incidents that are not the citizen's own and not closed.
    /// The server enforces this even when the page hides the button.
    /// </summary>
    public async Task<SupportResult> ToggleSupportAsync(int incidentId, string userId, CancellationToken ct = default)
    {
        var incident = await db.Incidents
            .Where(i => i.Id == incidentId && i.IsPublic)
            .Select(i => new { i.Status })
            .FirstOrDefaultAsync(ct);
        if (incident is null) return new SupportResult(SupportOutcome.NotFound, 0);
        if (incident.Status is IncidentStatus.Solved or IncidentStatus.Rejected) return new SupportResult(SupportOutcome.Closed, await CountAsync(incidentId, ct));

        var existing = await db.Supports.FirstOrDefaultAsync(s => s.IncidentId == incidentId && s.UserId == userId, ct);
        if (existing is not null)
        {
            db.Supports.Remove(existing);
            await db.SaveChangesAsync(ct);
            return new SupportResult(SupportOutcome.Removed, await CountAsync(incidentId, ct));
        }

        db.Supports.Add(new Support { IncidentId = incidentId, UserId = userId, CreatedAt = time.GetUtcNow().UtcDateTime });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // a second click arrived at the same time: the unique key kept the support single, it is there now
            db.ChangeTracker.Clear();
        }
        return new SupportResult(SupportOutcome.Added, await CountAsync(incidentId, ct));
    }

    private Task<int> CountAsync(int incidentId, CancellationToken ct) => db.Supports.CountAsync(s => s.IncidentId == incidentId, ct);

    // ---------------- duplicate hint ----------------

    /// <summary>
    /// Open public incidents of the same category within <see cref="NearbyRadiusMeters"/>, nearest first, at most
    /// <see cref="NearbyMaxResults"/>. The citizen's own incidents are left out (6.5.1).
    /// </summary>
    public async Task<List<NearbyIncident>> FindNearbyAsync(double latitude, double longitude, int? categoryId, string citizenId, CancellationToken ct = default, int max = NearbyMaxResults)
    {
        if (!IsFinite(latitude, longitude)) return [];
        var box = GeoHelper.BoundingBox(latitude, longitude, NearbyRadiusMeters);

        var candidates = await db.Incidents.AsNoTracking()
            .Where(i => i.IsPublic && (categoryId == null || i.CategoryId == categoryId) && i.CitizenId != citizenId
                        && i.Status != IncidentStatus.Solved && i.Status != IncidentStatus.Rejected
                        && i.Latitude >= box.MinLat && i.Latitude <= box.MaxLat && i.Longitude >= box.MinLng && i.Longitude <= box.MaxLng)
            .Select(i => new
            {
                i.Id, i.Description, i.Address, i.Status, i.Latitude, i.Longitude,
                SupportCount = i.Supports.Count,
                IsSupported = i.Supports.Any(s => s.UserId == citizenId),
                Cover = i.Photos.Where(p => p.Type == PhotoType.Before).OrderBy(p => p.Id).Select(p => p.FilePath).FirstOrDefault()
            })
            .ToListAsync(ct);

        return candidates
            .Select(i => (Item: i, Meters: GeoHelper.DistanceMeters(latitude, longitude, i.Latitude, i.Longitude)))
            .Where(x => x.Meters <= NearbyRadiusMeters)
            .OrderBy(x => x.Meters)
            .Take(max)
            .Select(x => new NearbyIncident(x.Item.Id, x.Item.Description, x.Item.Address, (int)Math.Round(x.Meters), x.Item.Status, x.Item.SupportCount, x.Item.Cover, x.Item.IsSupported))
            .ToList();
    }

    /// <summary>
    /// The owner rates a solved incident once, with an optional comment (6.6). The "only once" rule is enforced in the update itself,
    /// so two quick requests cannot both succeed.
    /// </summary>
    public async Task<FeedbackOutcome> GiveFeedbackAsync(string citizenId, int incidentId, int rating, string? comment, CancellationToken ct = default, bool share = false)
    {
        var incident = await db.Incidents.AsNoTracking().Where(i => i.Id == incidentId && i.CitizenId == citizenId)
            .Select(i => new { i.Status, i.Rating }).FirstOrDefaultAsync(ct);
        if (incident is null) return FeedbackOutcome.NotFound;
        if (incident.Status != IncidentStatus.Solved) return FeedbackOutcome.NotSolved;
        if (incident.Rating is not null) return FeedbackOutcome.AlreadyGiven;

        var text = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (rating is < 1 or > 5 || text?.Length > MaxFeedbackCommentLength) return FeedbackOutcome.Invalid;

        var now = time.GetUtcNow().UtcDateTime;
        var saved = await db.Incidents.Where(i => i.Id == incidentId && i.CitizenId == citizenId && i.Rating == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Rating, rating).SetProperty(i => i.FeedbackComment, text).SetProperty(i => i.FeedbackAt, now)
                .SetProperty(i => i.FeedbackShared, share && text != null), ct);
        return saved == 1 ? FeedbackOutcome.Saved : FeedbackOutcome.AlreadyGiven;
    }
}
