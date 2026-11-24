using Microsoft.EntityFrameworkCore;
using Npgsql;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Integration;

/// <summary>Database rules of PROJECT_PLAN 5: unique rules, cascade deletes, restricted deletes, rating range.</summary>
[Collection(IntegrationCollection.Name)]
public class DataModelTests(AppFactory factory)
{
    private static string? SqlState(DbUpdateException exception) => (exception.InnerException as PostgresException)?.SqlState;

    [Fact]
    public async Task The_same_routing_rule_cannot_be_added_twice()
    {
        await factory.WithDbAsync(async db =>
        {
            var existing = await db.RoutingRules.FirstAsync(r => r.DistrictId != null && r.RoadClass != null);
            db.RoutingRules.Add(new RoutingRule
            {
                CategoryId = existing.CategoryId, CityId = existing.CityId, DistrictId = existing.DistrictId,
                RoadClass = existing.RoadClass, InstitutionId = existing.InstitutionId
            });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.UniqueViolation, SqlState(error));
        });
    }

    [Fact]
    public async Task Null_district_and_null_road_class_count_as_equal_in_the_unique_index()
    {
        await factory.WithDbAsync(async db =>
        {
            // MASKİ: water, whole city, all road types
            var wholeCity = await db.RoutingRules.FirstAsync(r => r.DistrictId == null && r.RoadClass == null);
            db.RoutingRules.Add(new RoutingRule
            {
                CategoryId = wholeCity.CategoryId, CityId = wholeCity.CityId, DistrictId = null, RoadClass = null,
                InstitutionId = wholeCity.InstitutionId
            });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.UniqueViolation, SqlState(error));
        });
    }

    [Fact]
    public async Task A_road_class_rule_may_coexist_with_the_general_rule()
    {
        // "Roads" has a general rule for the city and a state-road rule: different road class, so it is allowed (seeded data proves it)
        await factory.WithDbAsync(async db =>
        {
            var roads = await db.RoutingRules.Where(r => r.Category.SortOrder == 3 && r.DistrictId == null).ToListAsync();
            Assert.Equal(2, roads.Count);
            Assert.Contains(roads, r => r.RoadClass == null);
            Assert.Contains(roads, r => r.RoadClass == RoadClass.State);
        });
    }

    [Fact]
    public async Task An_institution_with_rules_or_users_cannot_be_deleted()
    {
        await factory.WithDbAsync(async db =>
        {
            var institution = await db.Institutions.FirstAsync(i => i.Name == "MASKİ");
            db.Institutions.Remove(institution);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            // ON DELETE RESTRICT reports restrict_violation (23001); NO ACTION would report foreign_key_violation (23503)
            Assert.Equal(PostgresErrorCodes.RestrictViolation, SqlState(error));
        });
    }

    [Fact]
    public async Task The_rating_must_be_between_1_and_5()
    {
        await factory.WithDbAsync(async db =>
        {
            var incident = await db.Incidents.FirstAsync(i => i.Status == IncidentStatus.Solved);
            incident.Rating = 6;
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.CheckViolation, SqlState(error));
        });
    }

    [Fact]
    public async Task Deleting_an_incident_deletes_everything_that_belongs_to_it()
    {
        var incidentId = 0;
        await factory.WithDbAsync(async db =>
        {
            var citizen = await db.Users.FirstAsync(u => u.Email == AppFactory.CitizenEmail);
            var category = await db.Categories.FirstAsync();
            var district = await db.Districts.Include(d => d.City).FirstAsync();

            var incident = new Incident
            {
                CitizenId = citizen.Id, CategoryId = category.Id, CityId = district.CityId, DistrictId = district.Id,
                Description = "cascade test", Address = "somewhere", Latitude = 38.6, Longitude = 27.4
            };
            incident.Photos.Add(new IncidentPhoto { FilePath = "uploads/incidents/2026/11/none.jpg", Type = PhotoType.Before });
            incident.History.Add(new IncidentHistory { Type = HistoryType.Created, UserId = citizen.Id });
            incident.Messages.Add(new Message { SenderId = citizen.Id, Body = "hello" });
            incident.Comments.Add(new Comment { UserId = citizen.Id, Body = "comment" });
            incident.Supports.Add(new Support { UserId = citizen.Id });
            incident.Notifications.Add(new Notification { UserId = citizen.Id, Type = NotificationType.NewMessage });
            db.Incidents.Add(incident);
            await db.SaveChangesAsync();
            incidentId = incident.Id;
        });

        await factory.WithDbAsync(async db =>
        {
            Assert.Equal(1, await db.IncidentPhotos.CountAsync(p => p.IncidentId == incidentId));
            Assert.Equal(1, await db.Supports.CountAsync(s => s.IncidentId == incidentId));

            db.Incidents.Remove(await db.Incidents.SingleAsync(i => i.Id == incidentId));
            await db.SaveChangesAsync();
        });

        await factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Incidents.AnyAsync(i => i.Id == incidentId));
            Assert.False(await db.IncidentPhotos.AnyAsync(p => p.IncidentId == incidentId));
            Assert.False(await db.IncidentHistories.AnyAsync(h => h.IncidentId == incidentId));
            Assert.False(await db.Messages.AnyAsync(m => m.IncidentId == incidentId));
            Assert.False(await db.Comments.AnyAsync(c => c.IncidentId == incidentId));
            Assert.False(await db.Supports.AnyAsync(s => s.IncidentId == incidentId));
            Assert.False(await db.Notifications.AnyAsync(n => n.IncidentId == incidentId));
        });
    }

    [Fact]
    public async Task A_user_can_support_an_incident_only_once()
    {
        await factory.WithDbAsync(async db =>
        {
            var support = await db.Supports.FirstAsync();
            db.ChangeTracker.Clear();
            db.Supports.Add(new Support { IncidentId = support.IncidentId, UserId = support.UserId });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task Institution_names_are_unique()
    {
        await factory.WithDbAsync(async db =>
        {
            db.Institutions.Add(new Institution { Name = "MASKİ" });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(PostgresErrorCodes.UniqueViolation, SqlState(error));
        });
    }

    [Fact]
    public async Task Dates_are_stored_and_read_as_utc()
    {
        await factory.WithDbAsync(async db =>
        {
            var incident = await db.Incidents.AsNoTracking().FirstAsync();
            Assert.Equal(DateTimeKind.Utc, incident.CreatedAt.Kind);
            Assert.True(incident.CreatedAt < DateTime.UtcNow);
        });
    }

    [Fact]
    public async Task The_migration_is_applied_and_the_model_matches_it()
    {
        await factory.WithDbAsync(async db =>
        {
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            Assert.EndsWith("_InitialCreate", applied.First());
            Assert.EndsWith("_NotificationStatus", applied.Last());   // the status a notification announced
            Assert.Equal(2, applied.Count);
        });
    }
}
