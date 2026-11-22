using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E4: what an admin can do with an incident (assign / reassign, status, visibility, delete, comment delete).</summary>
[Collection(IntegrationCollection.Name)]
public class AdminIncidentServiceTests(AppFactory factory)
{
    private async Task<T> WithServiceAsync<T>(Func<IncidentAdminService, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IncidentAdminService>());
    }

    private Task<string> AdminIdAsync() => factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.AdminEmail).Select(u => u.Id).SingleAsync());

    private Task<string> CitizenIdAsync() => factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync());

    private Task<Incident> LoadAsync(int id)
        => factory.WithDbAsync(db => db.Incidents.AsNoTracking().Include(i => i.History).Include(i => i.Photos).Include(i => i.Messages).Include(i => i.Comments).SingleAsync(i => i.Id == id));

    private Task<List<Notification>> NotificationsAsync(int incidentId)
        => factory.WithDbAsync(db => db.Notifications.AsNoTracking().Where(n => n.IncidentId == incidentId).ToListAsync());

    // ---------------- Assign / reassign ----------------

    [Fact]
    public async Task Assigning_an_unassigned_incident_sends_it_to_the_institution_and_notifies_the_citizen_and_the_staff()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var staff1 = await scope.AddInstitutionUserAsync(inst.Id, "staff1");
        var staff2 = await scope.AddInstitutionUserAsync(inst.Id, "staff2");
        var incident = await scope.AddIncidentAsync(null, suffix: "Queue");
        var adminId = await AdminIdAsync();

        var result = await WithServiceAsync(s => s.AssignAsync(incident.Id, adminId, inst.Id, "  please handle  "));

        Assert.True(result.Succeeded);
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(inst.Id, saved.InstitutionId);
        Assert.Equal(IncidentStatus.New, saved.Status);
        Assert.Null(saved.RoutedVia); // assigned by an admin, not by a rule
        var entry = Assert.Single(saved.History);
        Assert.Equal(HistoryType.Transferred, entry.Type);
        Assert.Null(entry.FromInstitutionId); // first assignment
        Assert.Equal(inst.Id, entry.ToInstitutionId);
        Assert.Equal(adminId, entry.UserId);
        Assert.Equal("please handle", entry.Note);

        var notifications = await NotificationsAsync(incident.Id);
        Assert.Equal(3, notifications.Count);
        Assert.All(notifications, n => Assert.Equal(NotificationType.IncidentAssigned, n.Type));
        Assert.Equivalent(new[] { await CitizenIdAsync(), staff1.Id, staff2.Id }, notifications.Select(n => n.UserId));
    }

    [Fact]
    public async Task Reassigning_moves_the_incident_away_from_the_old_institution_and_resets_the_status()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        var staffA = await scope.AddInstitutionUserAsync(a.Id, "staffa");
        var staffB = await scope.AddInstitutionUserAsync(b.Id, "staffb");
        var incident = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, suffix: "Move");
        var adminId = await AdminIdAsync();

        var result = await WithServiceAsync(s => s.AssignAsync(incident.Id, adminId, b.Id, null));

        Assert.True(result.Succeeded);
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(b.Id, saved.InstitutionId);
        Assert.Equal(IncidentStatus.New, saved.Status);
        var entry = Assert.Single(saved.History);
        Assert.Equal(a.Id, entry.FromInstitutionId);
        Assert.Equal(b.Id, entry.ToInstitutionId);
        Assert.Equal(IncidentStatus.InProgress, entry.OldStatus);
        Assert.Equal(IncidentStatus.New, entry.NewStatus);
        Assert.Null(entry.Note);

        var notifications = await NotificationsAsync(incident.Id);
        Assert.All(notifications, n => Assert.Equal(NotificationType.Transferred, n.Type));
        Assert.Equivalent(new[] { await CitizenIdAsync(), staffB.Id }, notifications.Select(n => n.UserId));
        Assert.DoesNotContain(notifications, n => n.UserId == staffA.Id);
    }

    [Fact]
    public async Task Assigning_is_refused_when_it_would_change_nothing_or_the_target_cannot_be_used()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var a = await scope.AddInstitutionAsync("A");
        var inactive = await scope.AddInstitutionAsync("Inactive", active: false);
        var open = await scope.AddIncidentAsync(a.Id, IncidentStatus.InProgress, suffix: "Open");
        var closed = await scope.AddIncidentAsync(a.Id, IncidentStatus.Solved, suffix: "Closed", solvedAt: DateTime.UtcNow);
        var adminId = await AdminIdAsync();

        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.AssignAsync(open.Id, adminId, a.Id, null))).Status); // same institution
        Assert.Equal(ManageStatus.TargetInvalid, (await WithServiceAsync(s => s.AssignAsync(open.Id, adminId, inactive.Id, null))).Status);
        Assert.Equal(ManageStatus.TargetInvalid, (await WithServiceAsync(s => s.AssignAsync(open.Id, adminId, int.MaxValue, null))).Status);
        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.AssignAsync(open.Id, adminId, a.Id, new string('x', 501)))).Status);
        var other = await scope.AddInstitutionAsync("Other");
        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.AssignAsync(closed.Id, adminId, other.Id, null))).Status); // closed: reopen first
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.AssignAsync(int.MaxValue, adminId, other.Id, null))).Status);

        foreach (var incident in new[] { open, closed })
        {
            var saved = await LoadAsync(incident.Id);
            Assert.Equal(a.Id, saved.InstitutionId);
            Assert.Empty(saved.History);
            Assert.Empty(await NotificationsAsync(incident.Id));
        }
    }

    // ---------------- Status ----------------

    [Fact]
    public async Task An_admin_can_set_any_other_status_and_the_solved_time_follows_it()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(inst.Id, suffix: "Status");
        var adminId = await AdminIdAsync();

        Assert.True((await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, IncidentStatus.Solved, " fixed "))).Succeeded);
        var solved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.Solved, solved.Status);
        Assert.NotNull(solved.SolvedAt);
        var entry = Assert.Single(solved.History);
        Assert.Equal(HistoryType.StatusChanged, entry.Type);
        Assert.Equal((IncidentStatus.New, IncidentStatus.Solved), (entry.OldStatus!.Value, entry.NewStatus!.Value));
        Assert.Equal(adminId, entry.UserId);
        Assert.Equal("fixed", entry.Note);

        // a system status can be set too (a correction), and leaving "solved" clears the solved time
        Assert.True((await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, IncidentStatus.UnderReview, null))).Succeeded);
        var corrected = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.UnderReview, corrected.Status);
        Assert.Null(corrected.SolvedAt);
        Assert.Equal(2, corrected.History.Count);

        var notifications = await NotificationsAsync(incident.Id);
        Assert.Equal(2, notifications.Count);
        var citizenId = await CitizenIdAsync();
        Assert.All(notifications, n => Assert.Equal((citizenId, NotificationType.StatusChanged), (n.UserId, n.Type)));
    }

    [Fact]
    public async Task A_bad_status_change_changes_nothing()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(inst.Id, IncidentStatus.InProgress, suffix: "Bad");
        var adminId = await AdminIdAsync();

        Assert.Equal(ManageStatus.NoteRequired, (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, IncidentStatus.Rejected, "  "))).Status);
        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, IncidentStatus.InProgress, null))).Status); // already
        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, (IncidentStatus)99, null))).Status);
        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, IncidentStatus.Solved, new string('x', 501)))).Status);
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.ChangeStatusAsync(int.MaxValue, adminId, IncidentStatus.Solved, null))).Status);

        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.InProgress, saved.Status);
        Assert.Empty(saved.History);
        Assert.Empty(await NotificationsAsync(incident.Id));

        // a rejection with a note works
        Assert.True((await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, adminId, IncidentStatus.Rejected, "spam"))).Succeeded);
    }

    // ---------------- Visibility ----------------

    [Fact]
    public async Task Visibility_can_be_switched_and_a_no_op_is_reported()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var incident = await scope.AddIncidentAsync(inst.Id, suffix: "Vis");

        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.SetVisibilityAsync(incident.Id, true))).Status); // already public
        Assert.True((await WithServiceAsync(s => s.SetVisibilityAsync(incident.Id, false))).Succeeded);
        Assert.False((await LoadAsync(incident.Id)).IsPublic);
        Assert.True((await WithServiceAsync(s => s.SetVisibilityAsync(incident.Id, true))).Succeeded);
        Assert.True((await LoadAsync(incident.Id)).IsPublic);
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.SetVisibilityAsync(int.MaxValue, true))).Status);
    }

    // ---------------- Delete ----------------

    [Fact]
    public async Task Deleting_an_incident_removes_its_records_and_photo_files_but_nothing_else()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var staff = await scope.AddInstitutionUserAsync(inst.Id, "staff");
        var doomed = await scope.AddIncidentAsync(inst.Id, suffix: "Doomed");
        var kept = await scope.AddIncidentAsync(inst.Id, suffix: "Kept");
        var doomedPhoto = await scope.AddPhotoAsync(doomed.Id);
        var keptPhoto = await scope.AddPhotoAsync(kept.Id);
        var citizenId = await CitizenIdAsync();
        await scope.AddCommentAsync(doomed.Id, citizenId);
        await factory.WithDbAsync(async db =>
        {
            db.Messages.Add(new Message { IncidentId = doomed.Id, SenderId = staff.Id, IsFromInstitution = true, Body = "hi" });
            db.Supports.Add(new Support { IncidentId = doomed.Id, UserId = staff.Id });
            await db.SaveChangesAsync();
        });
        var adminId = await AdminIdAsync();
        Assert.True((await WithServiceAsync(s => s.ChangeStatusAsync(doomed.Id, adminId, IncidentStatus.InProgress, null))).Succeeded); // history + notification

        Assert.True((await WithServiceAsync(s => s.DeleteAsync(doomed.Id))).Succeeded);

        await factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Incidents.AnyAsync(i => i.Id == doomed.Id));
            Assert.False(await db.IncidentPhotos.AnyAsync(p => p.IncidentId == doomed.Id));
            Assert.False(await db.IncidentHistories.AnyAsync(h => h.IncidentId == doomed.Id));
            Assert.False(await db.Messages.AnyAsync(m => m.IncidentId == doomed.Id));
            Assert.False(await db.Comments.AnyAsync(c => c.IncidentId == doomed.Id));
            Assert.False(await db.Supports.AnyAsync(s => s.IncidentId == doomed.Id));
            Assert.False(await db.Notifications.AnyAsync(n => n.IncidentId == doomed.Id));
            Assert.True(await db.Incidents.AnyAsync(i => i.Id == kept.Id));
            Assert.True(await db.Users.AnyAsync(u => u.Id == citizenId)); // the people stay
        });
        Assert.False(File.Exists(Path.Combine(factory.UploadsRoot, doomedPhoto)));
        Assert.True(File.Exists(Path.Combine(factory.UploadsRoot, keptPhoto)));
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.DeleteAsync(doomed.Id))).Status);
    }

    [Fact]
    public async Task A_comment_is_only_deleted_through_its_own_incident()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var inst = await scope.AddInstitutionAsync("A");
        var first = await scope.AddIncidentAsync(inst.Id, suffix: "First");
        var second = await scope.AddIncidentAsync(inst.Id, suffix: "Second");
        var comment = await scope.AddCommentAsync(first.Id, await CitizenIdAsync());

        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.DeleteCommentAsync(second.Id, comment.Id))).Status);
        Assert.Single((await LoadAsync(first.Id)).Comments);

        Assert.True((await WithServiceAsync(s => s.DeleteCommentAsync(first.Id, comment.Id))).Succeeded);
        Assert.Empty((await LoadAsync(first.Id)).Comments);
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.DeleteCommentAsync(first.Id, comment.Id))).Status);
    }
}
