using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.Data;

/// <summary>
/// Adds the start data when it is missing (PROJECT_PLAN 11.2). Safe to run at every start.
/// Roles, administrator, cities and categories are always seeded; the demo data only in Development
/// when <c>Seed:DemoData</c> is true and <c>Seed:DemoPassword</c> is set.
/// </summary>
public class DbSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IConfiguration config,
    IWebHostEnvironment env,
    PhotoStorageService photos,
    TimeProvider time,
    ILogger<DbSeeder> logger)
{
    private const string DemoDescription = "Temizlik işleri, park-bahçeler, kaldırım ve çevre düzeni.";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private DateTime Now => time.GetUtcNow().UtcDateTime;
    private DateTime Ago(double days) => Now - TimeSpan.FromDays(days);

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedRolesAsync();
        var admin = await SeedAdminAsync();
        await SeedLocationsAsync(ct);
        await SeedCategoriesAsync(ct);

        if (env.IsDevelopment() && config.GetValue<bool>("Seed:DemoData"))
        {
            await SeedDemoDataAsync(admin, ct);
        }
    }

    // ---------------- Roles and administrator ----------------

    private async Task SeedRolesAsync()
    {
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                Check(await roleManager.CreateAsync(new IdentityRole(role)), $"role {role}");
            }
        }
    }

    private async Task<ApplicationUser?> SeedAdminAsync()
    {
        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:AdminEmail / Seed:AdminPassword are not set; no administrator was created.");
            return null;
        }

        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null) return existing;

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = config["Seed:AdminName"] ?? "Sistem Yöneticisi",
            PreferredLanguage = "tr",
            IsActive = true,
            CreatedAt = Now
        };
        Check(await userManager.CreateAsync(admin, password), "administrator");
        Check(await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin), "administrator role");
        return admin;
    }

    // ---------------- Cities, districts and categories ----------------

    private async Task SeedLocationsAsync(CancellationToken ct)
    {
        var cities = await ReadSeedAsync<List<CitySeed>>("cities.json");
        foreach (var seed in cities)
        {
            var city = await db.Cities.Include(c => c.Districts).FirstOrDefaultAsync(c => c.Name == seed.Name, ct);
            if (city is null)
            {
                city = new City { Name = seed.Name };
                db.Cities.Add(city);
            }
            foreach (var name in seed.Districts.Where(n => city.Districts.All(d => d.Name != n)))
            {
                city.Districts.Add(new District { Name = name });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedCategoriesAsync(CancellationToken ct)
    {
        if (await db.Categories.AnyAsync(ct)) return;
        var seeds = await ReadSeedAsync<List<CategorySeed>>("categories.json");
        db.Categories.AddRange(seeds.Select(s => new Category
        {
            NameTr = s.NameTr,
            NameEn = s.NameEn,
            Icon = s.Icon,
            ColorKey = s.ColorKey,
            SortOrder = s.SortOrder,
            IsActive = true
        }));
        await db.SaveChangesAsync(ct);
    }

    // ---------------- Demo data (Development only) ----------------

    private async Task SeedDemoDataAsync(ApplicationUser? admin, CancellationToken ct)
    {
        if (await db.Institutions.AnyAsync(ct)) return; // already seeded

        var demoPassword = config["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(demoPassword))
        {
            logger.LogWarning("Seed:DemoData is on but Seed:DemoPassword is not set; the demo data was skipped.");
            return;
        }

        var data = DemoDataFile.Load(env.ContentRootPath);
        var photosDir = ResolvePath(config["Seed:DemoPhotosPath"] ?? "../docs/ui-demo/img/photos");
        var logosDir = Path.GetFullPath(Path.Combine(photosDir, "..", "logos"));

        var city = await db.Cities.Include(c => c.Districts).FirstAsync(c => c.Name == "Manisa", ct);
        var districts = city.Districts.ToDictionary(d => d.Name);
        var categories = await db.Categories.ToDictionaryAsync(c => c.SortOrder, ct);

        // --- Institutions (the 6 from the demo + one municipality for every other district) ---
        var institutions = new Dictionary<string, Institution>();
        foreach (var d in data.Institutions)
        {
            var logo = await photos.CopyFromFileAsync(Path.Combine(logosDir, d.LogoFile), PhotoKind.Logo, ct);
            institutions[d.Key] = new Institution
            {
                Name = d.Name,
                Description = d.Description,
                ContactEmail = d.Email,
                ContactPhone = d.Phone,
                LogoPath = logo.Path,
                IsActive = true,
                CreatedAt = Ago(d.CreatedDaysAgo)
            };
        }

        var coveredByDemo = new[] { "Şehzadeler", "Yunusemre" };
        var otherDistricts = districts.Keys.Where(n => !coveredByDemo.Contains(n)).OrderBy(n => n, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), false)).ToList();
        foreach (var name in otherDistricts)
        {
            var slug = Slug(name);
            institutions[slug] = new Institution
            {
                Name = $"{name} Belediyesi",
                Description = DemoDescription,
                ContactEmail = $"iletisim@{slug}.urbanissue.io",
                IsActive = true,
                CreatedAt = Ago(118)
            };
        }
        db.Institutions.AddRange(institutions.Values);
        await db.SaveChangesAsync(ct);

        // --- Coordinator institutions ---
        foreach (var c in data.Coordinators)
        {
            categories[c.CategorySortOrder].DefaultInstitutionId = institutions[c.Institution].Id;
        }

        // --- Routing rules ---
        int[] districtCategories = [1, 4, 7, 2];
        const int roadCategory = 3;
        foreach (var r in data.Rules)
        {
            db.RoutingRules.Add(new RoutingRule
            {
                CategoryId = categories[r.CategorySortOrder].Id,
                CityId = city.Id,
                DistrictId = r.District is null ? null : districts[r.District].Id,
                RoadClass = r.RoadClass is null ? null : Enum.Parse<RoadClass>(r.RoadClass),
                InstitutionId = institutions[r.Institution].Id,
                CreatedAt = Ago(r.CreatedDaysAgo)
            });
        }
        foreach (var name in otherDistricts)
        {
            var institutionId = institutions[Slug(name)].Id;
            foreach (var sortOrder in districtCategories)
            {
                db.RoutingRules.Add(new RoutingRule { CategoryId = categories[sortOrder].Id, CityId = city.Id, DistrictId = districts[name].Id, InstitutionId = institutionId, CreatedAt = Ago(112) });
            }
            db.RoutingRules.Add(new RoutingRule { CategoryId = categories[roadCategory].Id, CityId = city.Id, DistrictId = districts[name].Id, RoadClass = RoadClass.Local, InstitutionId = institutionId, CreatedAt = Ago(57) });
        }
        await db.SaveChangesAsync(ct);

        // --- Users ---
        var people = new Dictionary<string, ApplicationUser>();
        if (admin is not null) people["a1"] = admin;

        foreach (var u in data.Users.Where(u => u.Role != AppRoles.SuperAdmin))
        {
            var user = await CreateUserAsync(u.FullName, u.Email, u.Phone, u.Language, u.Role,
                u.Institution is null ? null : institutions[u.Institution].Id, Ago(u.CreatedDaysAgo), demoPassword);
            people[u.Key] = user;
        }
        foreach (var name in otherDistricts)
        {
            var slug = Slug(name);
            people["u-" + slug] = await CreateUserAsync($"{name} Belediyesi Yetkilisi", $"yetkili@{slug}.urbanissue.io", null, "tr",
                AppRoles.InstitutionUser, institutions[slug].Id, Ago(112), demoPassword);
        }

        // --- Incidents ---
        var incidents = new Dictionary<int, Incident>();
        foreach (var d in data.Incidents)
        {
            incidents[d.PhotoNumber] = await BuildIncidentAsync(d, city, districts, categories, institutions, people, photosDir, ct);
        }
        db.Incidents.AddRange(incidents.Values);

        foreach (var c in data.Comments)
        {
            incidents[c.PhotoNumber].Comments.Add(new Comment { UserId = people[c.User].Id, Body = c.Body, CreatedAt = Ago(c.DaysAgo) });
        }
        foreach (var s in data.Supports)
        {
            incidents[s.PhotoNumber].Supports.Add(new Support { UserId = people[s.User].Id, CreatedAt = Ago(0.5) });
        }
        foreach (var n in data.Notifications.Where(n => people.ContainsKey(n.User)))
        {
            incidents[n.PhotoNumber].Notifications.Add(new Notification
            {
                UserId = people[n.User].Id,
                Type = Enum.Parse<NotificationType>(n.Type),
                IsRead = n.IsRead,
                CreatedAt = Ago(n.DaysAgo)
            });
        }
        db.ContactMessages.AddRange(data.ContactMessages.Select(m => new ContactMessage
        {
            Name = m.Name, Email = m.Email, Subject = m.Subject, Body = m.Body, IsRead = m.IsRead, CreatedAt = Ago(m.DaysAgo)
        }));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Demo data seeded: {Institutions} institutions, {Users} users, {Incidents} incidents.",
            institutions.Count, people.Count, incidents.Count);
    }

    private async Task<Incident> BuildIncidentAsync(
        DemoIncident d, City city, Dictionary<string, District> districts, Dictionary<int, Category> categories,
        Dictionary<string, Institution> institutions, Dictionary<string, ApplicationUser> people, string photosDir, CancellationToken ct)
    {
        var created = Ago(d.CreatedDaysAgo);
        var lastHistory = d.History.Min(h => h.DaysAgo);

        var incident = new Incident
        {
            CitizenId = people[d.Citizen].Id,
            CategoryId = categories[d.CategorySortOrder].Id,
            InstitutionId = d.Institution is null ? null : institutions[d.Institution].Id,
            Description = d.Description,
            Latitude = d.Latitude,
            Longitude = d.Longitude,
            Address = d.Address,
            CityId = city.Id,
            DistrictId = districts[d.District].Id,
            RoadClass = d.RoadClass is null ? null : Enum.Parse<RoadClass>(d.RoadClass),
            RoutedVia = d.RoutedVia is null ? null : Enum.Parse<RoutingSource>(d.RoutedVia),
            IsPublic = d.IsPublic,
            Status = Enum.Parse<IncidentStatus>(d.Status),
            CreatedAt = created,
            UpdatedAt = Ago(lastHistory),
            SolvedAt = d.SolvedDaysAgo is null ? null : Ago(d.SolvedDaysAgo.Value),
            Rating = d.Rating,
            FeedbackComment = d.FeedbackComment,
            FeedbackAt = d.FeedbackDaysAgo is null ? null : Ago(d.FeedbackDaysAgo.Value)
        };

        // Photos: before (and after) from the demo photo folder; a missing file only means no photo.
        await AddPhotoAsync(incident, Path.Combine(photosDir, $"incident-{d.PhotoNumber}.jpg"), PhotoType.Before, created, ct);
        foreach (var extra in d.ExtraBeforePhotos)
        {
            await AddPhotoAsync(incident, Path.Combine(photosDir, extra), PhotoType.Before, created, ct);
        }
        if (d.HasAfterPhoto)
        {
            await AddPhotoAsync(incident, Path.Combine(photosDir, $"incident-{d.PhotoNumber}-after.jpg"), PhotoType.After, incident.SolvedAt ?? created, ct);
        }

        foreach (var h in d.History)
        {
            incident.History.Add(new IncidentHistory
            {
                Type = Enum.Parse<HistoryType>(h.Type),
                OldStatus = h.OldStatus is null ? null : Enum.Parse<IncidentStatus>(h.OldStatus),
                NewStatus = h.NewStatus is null ? null : Enum.Parse<IncidentStatus>(h.NewStatus),
                FromInstitutionId = h.FromInstitution is null ? null : institutions[h.FromInstitution].Id,
                ToInstitutionId = h.ToInstitution is null ? null : institutions[h.ToInstitution].Id,
                Note = h.Note,
                UserId = people[h.User].Id,
                CreatedAt = Ago(h.DaysAgo)
            });
        }

        foreach (var m in d.Messages)
        {
            incident.Messages.Add(new Message
            {
                SenderId = people[m.Sender].Id,
                IsFromInstitution = m.FromInstitution,
                Body = m.Body,
                CreatedAt = Ago(m.DaysAgo)
            });
        }
        return incident;
    }

    private async Task AddPhotoAsync(Incident incident, string sourcePath, PhotoType type, DateTime at, CancellationToken ct)
    {
        var result = await photos.CopyFromFileAsync(sourcePath, PhotoKind.Incident, ct);
        if (!result.Succeeded)
        {
            logger.LogWarning("Demo photo {Path} was not added ({Result}); the incident has no {Type} photo.", sourcePath, result.Result, type);
            return;
        }
        incident.Photos.Add(new IncidentPhoto { FilePath = result.Path!, Type = type, CreatedAt = at });
    }

    private async Task<ApplicationUser> CreateUserAsync(
        string fullName, string email, string? phone, string language, string role, int? institutionId, DateTime createdAt, string password)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone,
            PreferredLanguage = language,
            InstitutionId = institutionId,
            IsActive = true,
            CreatedAt = createdAt
        };
        Check(await userManager.CreateAsync(user, password), $"user {email}");
        Check(await userManager.AddToRoleAsync(user, role), $"role of {email}");
        return user;
    }

    // ---------------- Helpers ----------------

    private string ResolvePath(string path)
        => Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(env.ContentRootPath, path));

    private async Task<T> ReadSeedAsync<T>(string fileName)
    {
        await using var stream = File.OpenRead(Path.Combine(env.ContentRootPath, "Data", "Seed", fileName));
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions)
               ?? throw new InvalidOperationException($"{fileName} is empty.");
    }

    private static void Check(IdentityResult result, string what)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Seeding {what} failed: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
    }

    /// <summary>"Alaşehir" becomes "alasehir" (used in demo e-mail addresses).</summary>
    public static string Slug(string name)
    {
        var map = new Dictionary<char, char> { ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u' };
        var builder = new StringBuilder();
        foreach (var ch in name.ToLowerInvariant())
        {
            builder.Append(map.TryGetValue(ch, out var mapped) ? mapped : ch);
        }
        return builder.ToString();
    }

    private record CitySeed(string Name, List<string> Districts);
    private record CategorySeed(string NameTr, string NameEn, string Icon, string ColorKey, int SortOrder);
}
