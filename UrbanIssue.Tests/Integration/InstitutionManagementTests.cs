using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>E2 / E3: what an institution can do with its requests: first review, status changes, transfers, messages.</summary>
[Collection(IntegrationCollection.Name)]
public class InstitutionManagementTests(AppFactory factory)
{
    private async Task<T> WithServiceAsync<T>(Func<IncidentManagementService, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IncidentManagementService>());
    }

    private Task<Incident> LoadAsync(int id)
        => factory.WithDbAsync(db => db.Incidents.AsNoTracking().Include(i => i.History).Include(i => i.Photos).Include(i => i.Messages).SingleAsync(i => i.Id == id));

    private Task<List<Notification>> NotificationsAsync(int incidentId)
        => factory.WithDbAsync(db => db.Notifications.AsNoTracking().Where(n => n.IncidentId == incidentId).ToListAsync());

    private Task<string> CitizenIdAsync() => factory.WithDbAsync(db => db.Users.Where(u => u.Email == AppFactory.CitizenEmail).Select(u => u.Id).SingleAsync());

    /// <summary>Two institutions, each with one user, and an incident of the first one.</summary>
    private async Task<(Institution A, ApplicationUser UserA, Institution B, ApplicationUser UserB, Incident Incident)> SetupAsync(
        AdminTestScope scope, IncidentStatus status = IncidentStatus.New)
    {
        var a = await scope.AddInstitutionAsync("A");
        var b = await scope.AddInstitutionAsync("B");
        var userA = await scope.AddInstitutionUserAsync(a.Id, "usera");
        var userB = await scope.AddInstitutionUserAsync(b.Id, "userb");
        var incident = await scope.AddIncidentAsync(a.Id, status);
        return (a, userA, b, userB, incident);
    }

    // ---------------- First review ----------------

    [Fact]
    public async Task The_first_look_moves_a_new_request_to_under_review_once()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope);
        var citizenId = await CitizenIdAsync();

        Assert.True(await WithServiceAsync(s => s.MarkUnderReviewAsync(incident.Id, a.Id, userA.Id)));
        Assert.False(await WithServiceAsync(s => s.MarkUnderReviewAsync(incident.Id, a.Id, userA.Id))); // second look changes nothing

        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.UnderReview, saved.Status);
        Assert.True(saved.UpdatedAt > incident.UpdatedAt);
        var entry = Assert.Single(saved.History);
        Assert.Equal(HistoryType.StatusChanged, entry.Type);
        Assert.Equal(IncidentStatus.New, entry.OldStatus);
        Assert.Equal(IncidentStatus.UnderReview, entry.NewStatus);
        Assert.Equal(userA.Id, entry.UserId);
        var notification = Assert.Single(await NotificationsAsync(incident.Id));
        Assert.Equal(citizenId, notification.UserId);
        Assert.Equal(NotificationType.StatusChanged, notification.Type);
        Assert.False(notification.IsRead);
    }

    [Fact]
    public async Task Another_institution_cannot_review_or_change_a_request()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (_, _, b, userB, incident) = await SetupAsync(scope);

        Assert.False(await WithServiceAsync(s => s.MarkUnderReviewAsync(incident.Id, b.Id, userB.Id)));
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, b.Id, userB.Id, IncidentStatus.InProgress, null, null))).Status);
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.TransferAsync(incident.Id, b.Id, userB.Id, b.Id, "x"))).Status);
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.SendMessageAsync(incident.Id, b.Id, userB.Id, "hello"))).Status);

        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.New, saved.Status);
        Assert.Empty(saved.History);
        Assert.Empty(saved.Messages);
        Assert.Empty(await NotificationsAsync(incident.Id));
    }

    // ---------------- Status ----------------

    [Fact]
    public async Task A_status_change_writes_the_note_to_the_timeline_and_notifies_the_citizen()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);

        var result = await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.InProgress, "  Ekip yolda  ", null));

        Assert.True(result.Succeeded);
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.InProgress, saved.Status);
        Assert.Null(saved.SolvedAt);
        var entry = Assert.Single(saved.History);
        Assert.Equal("Ekip yolda", entry.Note);
        Assert.Equal(IncidentStatus.UnderReview, entry.OldStatus);
        Assert.Equal(IncidentStatus.InProgress, entry.NewStatus);
        Assert.Single(await NotificationsAsync(incident.Id), n => n.Type == NotificationType.StatusChanged);
    }

    [Fact]
    public async Task Solving_stores_the_solved_time_and_an_optional_after_photo()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.InProgress);

        var result = await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.Solved, null, LogoFiles.Image("after.png")));

        Assert.True(result.Succeeded);
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.Solved, saved.Status);
        Assert.NotNull(saved.SolvedAt);
        var photo = Assert.Single(saved.Photos);
        Assert.Equal(PhotoType.After, photo.Type);
        Assert.True(File.Exists(Path.Combine(factory.UploadsRoot, photo.FilePath.Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public async Task Solving_without_a_photo_is_fine_and_a_photo_is_ignored_for_other_statuses()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);
        var other = await scope.AddIncidentAsync(a.Id, IncidentStatus.UnderReview, "Other");

        Assert.True((await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.Solved, null, null))).Succeeded);
        Assert.Empty((await LoadAsync(incident.Id)).Photos);

        Assert.True((await WithServiceAsync(s => s.ChangeStatusAsync(other.Id, a.Id, userA.Id, IncidentStatus.InProgress, null, LogoFiles.Image()))).Succeeded);
        Assert.Empty((await LoadAsync(other.Id)).Photos);
    }

    [Theory]
    [InlineData("text")]
    [InlineData("big")]
    public async Task A_rejected_after_photo_changes_nothing(string kind)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.InProgress);

        var result = await WithServiceAsync(s => s.ChangeStatusAsync(
            incident.Id, a.Id, userA.Id, IncidentStatus.Solved, "ok", kind == "text" ? LogoFiles.Text() : LogoFiles.TooLarge()));

        Assert.Equal(kind == "text" ? ManageStatus.PhotoInvalidType : ManageStatus.PhotoTooLarge, result.Status);
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(IncidentStatus.InProgress, saved.Status);
        Assert.Null(saved.SolvedAt);
        Assert.Empty(saved.History);
        Assert.Empty(saved.Photos);
        Assert.Empty(await NotificationsAsync(incident.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_rejection_needs_a_note(string? note)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);

        var refused = await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.Rejected, note, null));
        Assert.Equal(ManageStatus.NoteRequired, refused.Status);
        Assert.Equal(IncidentStatus.UnderReview, (await LoadAsync(incident.Id)).Status);

        var accepted = await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.Rejected, "Kapsam dışı", null));
        Assert.True(accepted.Succeeded);
        Assert.Equal("Kapsam dışı", (await LoadAsync(incident.Id)).History.Single().Note);
    }

    [Fact]
    public async Task Only_the_allowed_status_moves_work_and_a_closed_request_can_only_be_reopened()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);

        async Task<ManageStatus> Change(IncidentStatus to) => (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, to, "n", null))).Status;

        // The system statuses cannot be set by hand, and "same status" is no change
        Assert.Equal(ManageStatus.InvalidTransition, await Change(IncidentStatus.New));
        Assert.Equal(ManageStatus.InvalidTransition, await Change(IncidentStatus.UnderReview));
        Assert.Equal(ManageStatus.InvalidTransition, await Change((IncidentStatus)99));

        Assert.Equal(ManageStatus.Ok, await Change(IncidentStatus.Solved));
        Assert.NotNull((await LoadAsync(incident.Id)).SolvedAt);

        // Closed: only "reopen" (InProgress) is possible
        Assert.Equal(ManageStatus.InvalidTransition, await Change(IncidentStatus.Solved));
        Assert.Equal(ManageStatus.InvalidTransition, await Change(IncidentStatus.Rejected));
        Assert.Equal(ManageStatus.InvalidTransition, await Change(IncidentStatus.UnderReview));
        Assert.Equal(ManageStatus.Ok, await Change(IncidentStatus.InProgress));
        Assert.Null((await LoadAsync(incident.Id)).SolvedAt); // reopening clears the solved time

        Assert.Equal(ManageStatus.Ok, await Change(IncidentStatus.Rejected));
        Assert.Equal(ManageStatus.Ok, await Change(IncidentStatus.InProgress));

        var history = (await LoadAsync(incident.Id)).History.OrderBy(h => h.Id).ToList();
        Assert.Equal(4, history.Count); // exactly one entry per successful change
        Assert.Equal(4, (await NotificationsAsync(incident.Id)).Count);
    }

    [Fact]
    public async Task A_note_longer_than_500_characters_is_refused()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);

        var result = await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.InProgress, new string('x', 501), null));

        Assert.False(result.Succeeded);
        Assert.Equal(IncidentStatus.UnderReview, (await LoadAsync(incident.Id)).Status);
    }

    [Fact]
    public void The_status_rules_match_the_plan()
    {
        Assert.True(IncidentManagementService.CanChange(IncidentStatus.New, IncidentStatus.InProgress));
        Assert.True(IncidentManagementService.CanChange(IncidentStatus.UnderReview, IncidentStatus.Rejected));
        Assert.True(IncidentManagementService.CanChange(IncidentStatus.InProgress, IncidentStatus.Solved));
        Assert.True(IncidentManagementService.CanChange(IncidentStatus.Solved, IncidentStatus.InProgress));
        Assert.True(IncidentManagementService.CanChange(IncidentStatus.Rejected, IncidentStatus.InProgress));
        Assert.False(IncidentManagementService.CanChange(IncidentStatus.Solved, IncidentStatus.Rejected));
        Assert.False(IncidentManagementService.CanChange(IncidentStatus.Rejected, IncidentStatus.Solved));
        Assert.False(IncidentManagementService.CanChange(IncidentStatus.InProgress, IncidentStatus.InProgress));
        Assert.False(IncidentManagementService.CanChange(IncidentStatus.InProgress, IncidentStatus.New));
        Assert.False(IncidentManagementService.CanChange(IncidentStatus.InProgress, IncidentStatus.UnderReview));
    }

    // ---------------- Transfer ----------------

    [Fact]
    public async Task A_transfer_moves_the_request_resets_the_status_and_notifies_the_citizen_and_the_new_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, b, userB, incident) = await SetupAsync(scope, IncidentStatus.InProgress);
        var secondUserB = await scope.AddInstitutionUserAsync(b.Id, "userb2");
        var citizenId = await CitizenIdAsync();

        var result = await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, b.Id, "  Yanlış kuruma gelmiş  "));

        Assert.True(result.Succeeded);
        var saved = await LoadAsync(incident.Id);
        Assert.Equal(b.Id, saved.InstitutionId);
        Assert.Equal(IncidentStatus.New, saved.Status);
        var entry = Assert.Single(saved.History);
        Assert.Equal(HistoryType.Transferred, entry.Type);
        Assert.Equal(a.Id, entry.FromInstitutionId);
        Assert.Equal(b.Id, entry.ToInstitutionId);
        Assert.Equal("Yanlış kuruma gelmiş", entry.Note);
        Assert.Equal(userA.Id, entry.UserId);

        var notified = (await NotificationsAsync(incident.Id)).Select(n => n.UserId).OrderBy(x => x).ToList();
        Assert.Equal(new[] { citizenId, userB.Id, secondUserB.Id }.OrderBy(x => x).ToList(), notified); // citizen + every user of the new institution
        Assert.DoesNotContain(userA.Id, notified);
        Assert.All(await NotificationsAsync(incident.Id), n => Assert.Equal(NotificationType.Transferred, n.Type));

        // The old institution has lost the request completely
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.ChangeStatusAsync(incident.Id, a.Id, userA.Id, IncidentStatus.Solved, null, null))).Status);
        Assert.Equal(ManageStatus.NotFound, (await WithServiceAsync(s => s.SendMessageAsync(incident.Id, a.Id, userA.Id, "hello"))).Status);
        Assert.False(await WithServiceAsync(s => s.MarkUnderReviewAsync(incident.Id, a.Id, userA.Id)));
        Assert.True(await WithServiceAsync(s => s.MarkUnderReviewAsync(incident.Id, b.Id, userB.Id))); // and the new one reviews it as new
    }

    [Fact]
    public async Task A_transfer_needs_a_note_and_an_active_other_institution()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, b, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);
        var inactive = await scope.AddInstitutionAsync("Inactive", active: false);

        Assert.Equal(ManageStatus.NoteRequired, (await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, b.Id, null))).Status);
        Assert.Equal(ManageStatus.NoteRequired, (await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, b.Id, "  "))).Status);
        Assert.Equal(ManageStatus.TargetInvalid, (await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, a.Id, "x"))).Status);
        Assert.Equal(ManageStatus.TargetInvalid, (await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, inactive.Id, "x"))).Status);
        Assert.Equal(ManageStatus.TargetInvalid, (await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, int.MaxValue, "x"))).Status);
        Assert.Equal(ManageStatus.InvalidTransition, (await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, b.Id, new string('x', 501)))).Status);

        var saved = await LoadAsync(incident.Id);
        Assert.Equal(a.Id, saved.InstitutionId);
        Assert.Equal(IncidentStatus.UnderReview, saved.Status);
        Assert.Empty(saved.History);
        Assert.Empty(await NotificationsAsync(incident.Id));
    }

    [Theory]
    [InlineData(IncidentStatus.Solved)]
    [InlineData(IncidentStatus.Rejected)]
    public async Task A_closed_request_cannot_be_transferred(IncidentStatus status)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, b, _, incident) = await SetupAsync(scope, status);

        var result = await WithServiceAsync(s => s.TransferAsync(incident.Id, a.Id, userA.Id, b.Id, "x"));

        Assert.Equal(ManageStatus.InvalidTransition, result.Status);
        Assert.Equal(a.Id, (await LoadAsync(incident.Id)).InstitutionId);
    }

    // ---------------- Messages ----------------

    [Fact]
    public async Task The_institution_answers_the_citizen_and_the_citizen_is_notified()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.UnderReview);
        var citizenId = await CitizenIdAsync();

        var result = await WithServiceAsync(s => s.SendMessageAsync(incident.Id, a.Id, userA.Id, "  Yarın bakacağız.  "));

        Assert.True(result.Succeeded);
        var message = Assert.Single((await LoadAsync(incident.Id)).Messages);
        Assert.Equal("Yarın bakacağız.", message.Body);
        Assert.True(message.IsFromInstitution);
        Assert.Equal(userA.Id, message.SenderId);
        var notification = Assert.Single(await NotificationsAsync(incident.Id));
        Assert.Equal(NotificationType.NewMessage, notification.Type);
        Assert.Equal(citizenId, notification.UserId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_message_is_refused(string? body)
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope);

        Assert.Equal(ManageStatus.MessageInvalid, (await WithServiceAsync(s => s.SendMessageAsync(incident.Id, a.Id, userA.Id, body))).Status);
        Assert.Equal(ManageStatus.MessageInvalid, (await WithServiceAsync(s => s.SendMessageAsync(incident.Id, a.Id, userA.Id, new string('x', 1001)))).Status);
        Assert.Empty((await LoadAsync(incident.Id)).Messages);
        Assert.Empty(await NotificationsAsync(incident.Id));
    }

    [Fact]
    public async Task A_closed_request_can_still_be_answered()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var (a, userA, _, _, incident) = await SetupAsync(scope, IncidentStatus.Solved);

        Assert.True((await WithServiceAsync(s => s.SendMessageAsync(incident.Id, a.Id, userA.Id, "Rica ederiz"))).Succeeded);
    }
}
