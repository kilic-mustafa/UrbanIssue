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
            Assert.Equal(21, await db.Institutions.CountAsync()); // 6 from the demo + 15 other district municipalities
            // other tests register citizens too, so the four demo citizens are checked by their addresses
            var demoCitizens = new[] { "elif@example.com", "mert@example.com", "zeynep@example.com", "can@example.com" };
            Assert.Equal(4, await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id
                                   where r.Name == AppRoles.Citizen && demoCitizens.Contains(u.Email!) select u.Id).CountAsync());
            Assert.Equal(21, await CountUsersInRole(db, AppRoles.InstitutionUser)); // one user per institution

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
            Assert.Contains(roadRules, r => r.District?.Name == "Akhisar" && r.RoadClass == RoadClass.Local && r.Institution.Name == "Akhisar Belediyesi");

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
                .Include(i => i.Photos).Include(i => i.History).Include(i => i.Institution).Include(i => i.Category)
                .ToListAsync();

            Assert.Equal(23, incidents.Count);
            Assert.All(incidents, i => Assert.Contains(i.Photos, p => p.Type == PhotoType.Before));
            Assert.All(incidents, i => Assert.Equal(HistoryType.Created, i.History.OrderBy(h => h.CreatedAt).First().Type));

            // 5 solved incidents have an "after" photo
            Assert.Equal(5, incidents.Count(i => i.Photos.Any(p => p.Type == PhotoType.After)));

            // like the demo, eleven incidents have a second "before" photo (arrows and the photos icon on the detail pages)
            Assert.Equal(11, incidents.Count(i => i.Photos.Count(p => p.Type == PhotoType.Before) == 2));
            Assert.Equal(12, incidents.Count(i => i.Photos.Count(p => p.Type == PhotoType.Before) == 1));
            Assert.Equal(5, incidents.Count(i => i.Status == IncidentStatus.Solved));

            // rule routed, coordinator routed, transferred, state road, unassigned
            Assert.Contains(incidents, i => i.RoutedVia == RoutingSource.CategoryDefault && i.Category.NameTr == "Terk Edilmiş Araç");
            Assert.Equal(2, incidents.Count(i => i.History.Any(h => h.Type == HistoryType.Transferred)));
            var stateRoad = Assert.Single(incidents, i => i.RoadClass == RoadClass.State);
            Assert.Equal("Karayolları Manisa Şube Şefliği", stateRoad.Institution!.Name);

            var unassigned = Assert.Single(incidents, i => i.InstitutionId == null);
            Assert.Equal("Gürültü", unassigned.Category.NameTr);
            Assert.False(unassigned.IsPublic);
            Assert.Null(unassigned.RoutedVia);
        });
    }

    [Fact]
    public async Task Sample_photo_files_exist_in_uploads()
    {
        var paths = await factory.WithDbAsync(db => db.IncidentPhotos.Select(p => p.FilePath).ToListAsync());

        Assert.Equal(39, paths.Count); // 23 main + 11 second "before" photos + 5 "after"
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
            Assert.Equal(3, await db.Messages.CountAsync());
            Assert.Equal(8, await db.Comments.CountAsync());
            Assert.Equal(8, await db.Supports.CountAsync());
            Assert.Equal(20, await db.Notifications.CountAsync());
            Assert.Equal(3, await db.ContactMessages.CountAsync());

            // messages: institution side and citizen side
            Assert.Equal(2, await db.Messages.CountAsync(m => m.IsFromInstitution));
            // feedback (rating) of four solved incidents
            Assert.Equal(4, await db.Incidents.CountAsync(i => i.Rating != null));
        });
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

    private static async Task<int> CountUsersInRole(AppDbContext db, string role)
        => await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where r.Name == role select ur.UserId).CountAsync();

    private static async Task<string> CountEverything(AppDbContext db)
        => string.Join(",", await db.Users.CountAsync(), await db.Institutions.CountAsync(), await db.Categories.CountAsync(),
            await db.Districts.CountAsync(), await db.RoutingRules.CountAsync(), await db.Incidents.CountAsync(),
            await db.IncidentPhotos.CountAsync(), await db.Notifications.CountAsync(), await db.ContactMessages.CountAsync());
}
