using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Infrastructure;

/// <summary>
/// Creates test records with a unique prefix in the shared test database and removes everything with that prefix again
/// (rules, users, categories, institutions, cities) when the test ends, even if it failed. The category order is restored
/// too. This keeps the exact-count tests of the seeded data (SeederTests) valid, whatever order the tests run in.
/// </summary>
public sealed class AdminTestScope : IAsyncDisposable
{
    public const string UserPassword = "Pass-test1";

    private readonly AppFactory _factory;
    private readonly Dictionary<int, int> _categoryOrder;

    /// <summary>Lowercase and without spaces: it is used inside e-mail addresses too.</summary>
    public string Prefix { get; } = "e1" + Guid.NewGuid().ToString("N")[..8];

    private AdminTestScope(AppFactory factory, Dictionary<int, int> categoryOrder)
    {
        _factory = factory;
        _categoryOrder = categoryOrder;
    }

    public static async Task<AdminTestScope> CreateAsync(AppFactory factory)
    {
        var order = await factory.WithDbAsync(db => db.Categories.ToDictionaryAsync(c => c.Id, c => c.SortOrder));
        return new AdminTestScope(factory, order);
    }

    /// <summary>A name that carries the prefix, e.g. "e1ab12cd34 Water".</summary>
    public string Name(string suffix) => $"{Prefix} {suffix}";

    public string Email(string localPart) => $"{Prefix}.{localPart}@example.com";

    public Task<Institution> AddInstitutionAsync(string suffix = "Institution", bool active = true)
        => _factory.WithDbAsync(async db =>
        {
            var institution = new Institution { Name = Name(suffix), IsActive = active };
            db.Institutions.Add(institution);
            await db.SaveChangesAsync();
            return institution;
        });

    public Task<Category> AddCategoryAsync(string suffix = "Category", int? defaultInstitutionId = null, bool active = true)
        => _factory.WithDbAsync(async db =>
        {
            var next = (await db.Categories.MaxAsync(c => (int?)c.SortOrder) ?? 0) + 1;
            var category = new Category
            {
                NameTr = Name(suffix), NameEn = Name(suffix + " EN"), Icon = "bi-tag", ColorKey = "blue",
                SortOrder = next, DefaultInstitutionId = defaultInstitutionId, IsActive = active
            };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            return category;
        });

    /// <summary>A city with one district, to prove that a district of another city is refused.</summary>
    public Task<(City City, District District)> AddCityAsync()
        => _factory.WithDbAsync(async db =>
        {
            var city = new City { Name = Name("City") };
            city.Districts.Add(new District { Name = Name("District") });
            db.Cities.Add(city);
            await db.SaveChangesAsync();
            return (city, city.Districts[0]);
        });

    /// <summary>An incident of the seeded citizen Elif, assigned to <paramref name="institutionId"/> (null = unassigned). Removed with the scope.</summary>
    public Task<Incident> AddIncidentAsync(
        int? institutionId, IncidentStatus status = IncidentStatus.New, string suffix = "Incident", int categorySortOrder = 1,
        DateTime? createdAt = null, DateTime? solvedAt = null, int? rating = null, double latitude = 38.62, double longitude = 27.40,
        string? citizenId = null, bool isPublic = true)
        => _factory.WithDbAsync(async db =>
        {
            var owner = citizenId ?? await db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync();
            var categoryId = await db.Categories.Where(c => c.SortOrder == categorySortOrder).Select(c => c.Id).SingleAsync();
            var city = await db.Cities.SingleAsync(c => c.Name == "Manisa");
            var districtId = await db.Districts.Where(d => d.CityId == city.Id && d.Name == "Yunusemre").Select(d => d.Id).SingleAsync();
            var created = createdAt ?? DateTime.UtcNow.AddHours(-2);
            var incident = new Incident
            {
                CitizenId = owner, CategoryId = categoryId, InstitutionId = institutionId,
                Description = Name(suffix), Latitude = latitude, Longitude = longitude, Address = "Test Mah., Yunusemre / Manisa",
                CityId = city.Id, DistrictId = districtId, Status = status, CreatedAt = created, UpdatedAt = created,
                SolvedAt = solvedAt, Rating = rating, IsPublic = isPublic
            };
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            return incident;
        });

    public async Task<ApplicationUser> AddInstitutionUserAsync(int institutionId, string localPart = "user", string password = UserPassword)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = Email(localPart);
        var user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FullName = $"Test {localPart}", InstitutionId = institutionId
        };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, AppRoles.InstitutionUser)).Succeeded);
        return user;
    }


    /// <summary>A citizen with the prefix in the e-mail address (removed with the scope).</summary>
    public async Task<ApplicationUser> AddCitizenAsync(string localPart = "citizen", string fullName = "Test Citizen", string password = UserPassword, string? phone = null)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = Email(localPart);
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName, PhoneNumber = phone };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, AppRoles.Citizen)).Succeeded);
        return user;
    }

    /// <summary>A public comment (the incident is removed with the scope, the comment goes with it).</summary>
    public Task<Comment> AddCommentAsync(int incidentId, string userId, string body = "A comment")
        => _factory.WithDbAsync(async db =>
        {
            var comment = new Comment { IncidentId = incidentId, UserId = userId, Body = body, CreatedAt = DateTime.UtcNow };
            db.Comments.Add(comment);
            await db.SaveChangesAsync();
            return comment;
        });

    /// <summary>A contact form message whose subject carries the prefix (removed with the scope).</summary>
    public Task<ContactMessage> AddContactMessageAsync(string suffix = "Subject", bool isRead = false, DateTime? createdAt = null, string body = "Hello there")
        => _factory.WithDbAsync(async db =>
        {
            var message = new ContactMessage
            {
                Name = "Test Sender", Email = Email("sender"), Subject = Name(suffix), Body = body, IsRead = isRead,
                CreatedAt = createdAt ?? DateTime.UtcNow
            };
            db.ContactMessages.Add(message);
            await db.SaveChangesAsync();
            return message;
        });

    /// <summary>Puts a photo of the incident in the test uploads folder and the database; returns its relative path.</summary>
    public async Task<string> AddPhotoAsync(int incidentId, PhotoType type = PhotoType.Before)
    {
        var relative = $"uploads/incidents/test/{Guid.NewGuid():N}.jpg";
        var full = Path.Combine(_factory.UploadsRoot, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, LogoFiles.Png);
        await _factory.WithDbAsync(async db =>
        {
            db.IncidentPhotos.Add(new IncidentPhoto { IncidentId = incidentId, FilePath = relative, Type = type, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        return relative;
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.WithDbAsync(async db =>
        {
            var institutionIds = await db.Institutions.Where(i => i.Name.StartsWith(Prefix)).Select(i => i.Id).ToListAsync();
            var categoryIds = await db.Categories.Where(c => c.NameTr.StartsWith(Prefix)).Select(c => c.Id).ToListAsync();
            var cityIds = await db.Cities.Where(c => c.Name.StartsWith(Prefix)).Select(c => c.Id).ToListAsync();

            await db.ContactMessages.Where(m => m.Subject.StartsWith(Prefix)).ExecuteDeleteAsync();
            // Incidents first: their history, messages, photos and notifications go with them and no longer block users or institutions
            await db.Incidents.Where(i => i.Description.StartsWith(Prefix)).ExecuteDeleteAsync();
            await db.RoutingRules
                .Where(r => institutionIds.Contains(r.InstitutionId) || categoryIds.Contains(r.CategoryId) || cityIds.Contains(r.CityId))
                .ExecuteDeleteAsync();
            await db.Users
                .Where(u => (u.InstitutionId != null && institutionIds.Contains(u.InstitutionId.Value)) || u.Email!.StartsWith(Prefix))
                .ExecuteDeleteAsync();
            await db.Categories.Where(c => categoryIds.Contains(c.Id)).ExecuteDeleteAsync();
            await db.Institutions.Where(i => institutionIds.Contains(i.Id)).ExecuteDeleteAsync();
            await db.Districts.Where(d => cityIds.Contains(d.CityId)).ExecuteDeleteAsync();
            await db.Cities.Where(c => cityIds.Contains(c.Id)).ExecuteDeleteAsync();

            foreach (var (id, order) in _categoryOrder)
            {
                await db.Categories.Where(c => c.Id == id && c.SortOrder != order).ExecuteUpdateAsync(s => s.SetProperty(c => c.SortOrder, order));
            }
        });
    }
}

/// <summary>Small upload files for the logo and "after" photo tests (the photo uploads of the citizen side use <see cref="TestFiles"/>).</summary>
public static class LogoFiles
{
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 1, 2, 3, 4];

    public static FormFile Image(string name = "logo.png", string contentType = "image/png", byte[]? bytes = null)
    {
        var data = bytes ?? Png;
        return new FormFile(new MemoryStream(data), 0, data.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = contentType };
    }

    public static FormFile Text(string name = "notes.txt")
    {
        var data = "not an image"u8.ToArray();
        return new FormFile(new MemoryStream(data), 0, data.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = "text/plain" };
    }

    /// <summary>A file that claims to be 6 MB (only the length is checked, nothing is read).</summary>
    public static FormFile TooLarge(string name = "big.png")
        => new(new MemoryStream(Png), 0, 6 * 1024 * 1024, "file", name) { Headers = new HeaderDictionary(), ContentType = "image/png" };
}

public static class AdminHttp
{
    /// <summary>Loads a page for its token and posts a multipart form (text fields and optionally one file).</summary>
    public static async Task<HttpResponseMessage> PostMultipartAsync(
        HttpClient client, string pageUrl, string postUrl, Dictionary<string, string> fields, (string Field, string FileName, string ContentType, byte[] Bytes)? file = null)
    {
        var page = await client.GetAsync(pageUrl);
        var token = HttpHelpers.ExtractToken(await page.Content.ReadAsStringAsync());

        var content = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        foreach (var (key, value) in fields) content.Add(new StringContent(value), key);
        if (file is { } f)
        {
            var part = new ByteArrayContent(f.Bytes);
            part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(f.ContentType);
            content.Add(part, f.Field, f.FileName);
        }
        return await client.PostAsync(postUrl, content);
    }

    /// <summary>The page text with HTML entities decoded (apostrophes and similar are encoded by Razor).</summary>
    public static async Task<string> TextAsync(HttpResponseMessage response)
        => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    public static Task<HttpClient> AdminAsync(AppFactory factory)
        => HttpHelpers.SignedInClientAsync(factory, AppFactory.AdminEmail, AppFactory.AdminPassword);

    public static string Id(int id) => id.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
