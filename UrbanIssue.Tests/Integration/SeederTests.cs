using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class SeederTests(AppFactory factory)
{
    [Fact]
    public async Task Roles_and_the_administrator_exist()
    {
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in AppRoles.All) Assert.True(await roles.RoleExistsAsync(role), role);

        var admin = await users.FindByEmailAsync(AppFactory.AdminEmail);
        Assert.NotNull(admin);
        Assert.True(await users.IsInRoleAsync(admin, AppRoles.SuperAdmin));
        Assert.True(admin.IsActive);
        Assert.Null(admin.InstitutionId);
    }

    [Fact]
    public async Task Manisa_and_its_17_districts_exist()
    {
        var names = await factory.WithDbAsync(db => db.Districts.Where(d => d.City.Name == "Manisa").Select(d => d.Name).ToListAsync());
        var cities = await factory.WithDbAsync(db => db.Cities.CountAsync());

        Assert.Equal(1, cities);
        Assert.Equal(17, names.Count);
        Assert.Contains("Şehzadeler", names);
        Assert.Contains("Yunusemre", names);
        Assert.Contains("Köprübaşı", names);
    }

    [Fact]
    public async Task Eleven_categories_with_both_languages_exist()
    {
        var categories = await factory.WithDbAsync(db => db.Categories.OrderBy(c => c.SortOrder).ToListAsync());

        Assert.Equal(11, categories.Count);
        Assert.Equal("Çöp ve Atık", categories[0].NameTr);
        Assert.Equal("Rubbish & Waste", categories[0].NameEn);
        Assert.All(categories, c => Assert.False(string.IsNullOrWhiteSpace(c.NameEn)));
        Assert.All(categories, c => Assert.Contains(c.ColorKey, new[] { "blue", "coral", "sun", "mint", "violet" }));
        Assert.All(categories, c => Assert.StartsWith("bi-", c.Icon));
    }

    [Fact]
    public async Task Demo_institutions_users_and_coordinators_exist()
    {
        await factory.WithDbAsync(async db =>
        {
            Assert.Equal(6, await db.Institutions.CountAsync()); // Büyükşehir, Yunusemre, Şehzadeler (central districts), MASKİ, GDZ, Karayolları
            Assert.Equal(4, await CountUsersInRole(db, AppRoles.Citizen));
            Assert.Equal(6, await CountUsersInRole(db, AppRoles.InstitutionUser)); // one user per institution

            // every institution has an institution user
            var withoutUser = await db.Institutions.CountAsync(i => !db.Users.Any(u => u.InstitutionId == i.Id));
            Assert.Equal(0, withoutUser);

            var coordinators = await db.Categories.Where(c => c.DefaultInstitutionId != null).Include(c => c.DefaultInstitution).ToListAsync();
            Assert.Equal(2, coordinators.Count);
            Assert.All(coordinators, c => Assert.Equal("Manisa Büyükşehir Belediyesi", c.DefaultInstitution!.Name));
            Assert.Equal(["Terk Edilmiş Araç", "Diğer"], coordinators.OrderBy(c => c.SortOrder).Select(c => c.NameTr).ToArray());
        });
    }

    [Fact]
    public async Task Institution_logos_are_copied_to_uploads()
    {
        var logos = await factory.WithDbAsync(db => db.Institutions.Where(i => i.LogoPath != null).Select(i => i.LogoPath!).ToListAsync());

        Assert.Equal(6, logos.Count);
        Assert.All(logos, path =>
        {
            Assert.Matches(@"^uploads/logos/[0-9a-f]{32}\.png$", path);
            Assert.True(File.Exists(Path.Combine(factory.UploadsRoot, path)), path);
        });
    }

    [Fact]
    public async Task Routing_rules_follow_the_plan_without_duplicates()
    {
        await factory.WithDbAsync(async db =>
        {
            var rules = await db.RoutingRules.Include(r => r.Institution).Include(r => r.Category).Include(r => r.District).ToListAsync();

            var roadRules = rules.Where(r => r.Category.SortOrder == 3).ToList();
            Assert.Contains(roadRules, r => r.DistrictId == null && r.RoadClass == null && r.Institution.Name == "Manisa Büyükşehir Belediyesi");
            Assert.Contains(roadRules, r => r.DistrictId == null && r.RoadClass == RoadClass.State && r.Institution.Name == "Karayolları Manisa Şube Şefliği");
            Assert.Contains(roadRules, r => r.District?.Name == "Yunusemre" && r.RoadClass == RoadClass.Local && r.Institution.Name == "Yunusemre Belediyesi");
            Assert.Contains(roadRules, r => r.District?.Name == "Şehzadeler" && r.RoadClass == RoadClass.Local && r.Institution.Name == "Şehzadeler Belediyesi");

            // only the central districts have a municipality: no rule names any other district
            Assert.All(rules.Where(r => r.District is not null), r => Assert.Contains(r.District!.Name, new[] { "Yunusemre", "Şehzadeler" }));

            // sidewalk on a main street -> metropolitan municipality
            Assert.Contains(rules, r => r.Category.SortOrder == 4 && r.RoadClass == RoadClass.Main && r.DistrictId == null && r.Institution.Name == "Manisa Büyükşehir Belediyesi");
            Assert.Contains(rules, r => r.Category.SortOrder == 5 && r.Institution.Name == "MASKİ");
            Assert.Contains(rules, r => r.Category.SortOrder == 6 && r.Institution.Name == "GDZ Elektrik Dağıtım");

            // no rule for noise (so it can end up in the admin queue)
            Assert.DoesNotContain(rules, r => r.Category.SortOrder == 10);

            var keys = rules.Select(r => (r.CategoryId, r.CityId, r.DistrictId, r.RoadClass)).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
        });
    }

    [Fact]
    public async Task Sample_incidents_have_photos_history_and_the_scenarios_of_the_plan()
    {
        await factory.WithDbAsync(async db =>
        {
            var incidents = await db.Incidents
                .Include(i => i.Photos).Include(i => i.History).ThenInclude(h => h.User).Include(i => i.Institution).Include(i => i.Category)
                .ToListAsync();

            Assert.Equal(102, incidents.Count);
            Assert.All(incidents, i => Assert.Contains(i.Photos, p => p.Type == PhotoType.Before));
            Assert.All(incidents, i => Assert.Equal(HistoryType.Created, i.History.OrderBy(h => h.CreatedAt).First().Type));

            // 17 solved incidents, 5 of them with an "after" photo
            Assert.Equal(5, incidents.Count(i => i.Photos.Any(p => p.Type == PhotoType.After)));
            Assert.Equal(17, incidents.Count(i => i.Status == IncidentStatus.Solved));

            // every incident has its own photo (no photo is used twice); one has a second "before" photo (arrows and the photos icon on the detail pages)
            Assert.Equal(1, incidents.Count(i => i.Photos.Count(p => p.Type == PhotoType.Before) == 2));
            Assert.Equal(101, incidents.Count(i => i.Photos.Count(p => p.Type == PhotoType.Before) == 1));

            // rule routed, coordinator routed, transferred, state road, unassigned
            Assert.Contains(incidents, i => i.RoutedVia == RoutingSource.CategoryDefault && i.Category.NameTr == "Terk Edilmiş Araç");
            Assert.Equal(10, incidents.Count(i => i.History.Any(h => h.Type == HistoryType.Transferred)));
            var stateRoads = incidents.Where(i => i.RoadClass == RoadClass.State).ToList();
            Assert.Equal(3, stateRoads.Count);
            Assert.All(stateRoads, i => Assert.Equal("Karayolları Manisa Şube Şefliği", i.Institution!.Name));

            // the admin queue: noise has no routing rule, so five requests wait for an assignment
            var unassigned = incidents.Where(i => i.InstitutionId == null).ToList();
            Assert.Equal(5, unassigned.Count);
            Assert.All(unassigned, i =>
            {
                Assert.Equal("Gürültü", i.Category.NameTr);
                Assert.False(i.IsPublic);
                Assert.Null(i.RoutedVia);
            });

            // requests the administrator handed out of the queue or moved between institutions carry a Transferred entry of the admin
            Assert.Equal(3, incidents.Count(i => i.History.Any(h => h.Type == HistoryType.Transferred && h.User.Email == "admin@urbanissue.io")));
        });
    }

    [Fact]
    public async Task Sample_photo_files_exist_in_uploads()
    {
        var paths = await factory.WithDbAsync(db => db.IncidentPhotos.Select(p => p.FilePath).ToListAsync());

        Assert.Equal(108, paths.Count); // 102 main + 1 second "before" photo + 5 "after"
        Assert.All(paths, path =>
        {
            Assert.Matches(@"^uploads/incidents/\d{4}/\d{2}/[0-9a-f]{32}\.jpg$", path);
            Assert.True(File.Exists(Path.Combine(factory.UploadsRoot, path)), path);
        });
    }

    [Fact]
    public async Task Sample_conversations_notifications_and_contact_messages_exist()
    {
        await factory.WithDbAsync(async db =>
        {
            Assert.Equal(57, await db.Messages.CountAsync());
            Assert.Equal(124, await db.Comments.CountAsync());
            Assert.Equal(523, await db.Supports.CountAsync());
            // 85 notifications of the demo data (83 + the two read "to assign" notices of the administrator); counted for the demo users only,
            // because other tests (registration, counters) add users and notifications of their own to the shared database
            Assert.Equal(85, await db.Notifications.CountAsync(n => DemoUserEmails.Contains(n.User.Email!)));
            Assert.Equal(7, await db.ContactMessages.CountAsync());

            // messages: institution side and citizen side
            Assert.Equal(36, await db.Messages.CountAsync(m => m.IsFromInstitution));
            // feedback (rating) of thirteen solved incidents
            Assert.Equal(13, await db.Incidents.CountAsync(i => i.Rating != null));
        });
    }

    [Fact]
    public async Task A_database_seeded_earlier_receives_the_later_samples_once()
    {
        var later = DemoDataFile.Load(Path.Combine(TestDatabase.RepoRoot, "UrbanIssue.Web")).Incidents.Where(d => d.AddedLater).Select(d => d.Description).ToList();
        Assert.Equal(36, later.Count);
        Assert.Equal(later.Count, later.Distinct().Count());
        // as if this database had been seeded before these samples existed
        await factory.WithDbAsync(db => db.Incidents.Where(i => later.Contains(i.Description)).ExecuteDeleteAsync());

        await SeedAgainAsync();
        Assert.Equal(36, await factory.WithDbAsync(db => db.Incidents.CountAsync(i => later.Contains(i.Description))));

        // one removed by an administrator stays removed
        await factory.WithDbAsync(db => db.Incidents.Where(i => i.Description == later[0]).ExecuteDeleteAsync());
        await SeedAgainAsync();
        Assert.Equal(35, await factory.WithDbAsync(db => db.Incidents.CountAsync(i => later.Contains(i.Description))));

        // put the set back for the other tests
        await factory.WithDbAsync(db => db.Incidents.Where(i => later.Contains(i.Description)).ExecuteDeleteAsync());
        await SeedAgainAsync();
    }

    private async Task SeedAgainAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    }

    [Fact]
    public async Task Seeding_again_does_not_duplicate_anything()
    {
        var before = await factory.WithDbAsync(CountEverything);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
        }

        var after = await factory.WithDbAsync(CountEverything);
        Assert.Equal(before, after);
    }


    /// <summary>The users of the demo data. Other test classes register or create users in the shared database, so the counts only look at these.</summary>
    private static readonly string[] DemoUserEmails =
    [
        "elif@example.com", "mert@example.com", "zeynep@example.com", "can@example.com",
        "ahmet@mbb.urbanissue.io", "selin@yunusemre.urbanissue.io", "burak@sehzadeler.urbanissue.io",
        "hakan@maski.urbanissue.io", "deniz@gdz.urbanissue.io", "murat@kgm.urbanissue.io", "admin@urbanissue.io"
    ];

    private static async Task<int> CountUsersInRole(AppDbContext db, string role)
        => await (from ur in db.UserRoles
                  join r in db.Roles on ur.RoleId equals r.Id
                  join u in db.Users on ur.UserId equals u.Id
                  where r.Name == role && DemoUserEmails.Contains(u.Email!)
                  select ur.UserId).CountAsync();

    private static async Task<string> CountEverything(AppDbContext db)
        => string.Join(",", await db.Users.CountAsync(), await db.Institutions.CountAsync(), await db.Categories.CountAsync(),
            await db.Districts.CountAsync(), await db.RoutingRules.CountAsync(), await db.Incidents.CountAsync(),
            await db.IncidentPhotos.CountAsync(), await db.Notifications.CountAsync(), await db.ContactMessages.CountAsync());
}
