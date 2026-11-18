using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Unit;

public class HistoryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static IncidentHistoryService Service() => new(new FixedTime());

    [Fact]
    public void Created_records_the_routed_institution()
    {
        var incident = new Incident();
        var entry = Service().AddCreated(incident, "citizen-1", routedTo: 4);

        Assert.Same(entry, Assert.Single(incident.History));
        Assert.Equal(HistoryType.Created, entry.Type);
        Assert.Equal(4, entry.ToInstitutionId);
        Assert.Null(entry.FromInstitutionId);
        Assert.Equal("citizen-1", entry.UserId);
        Assert.Equal(Now.UtcDateTime, entry.CreatedAt);
    }

    [Fact]
    public void Created_without_an_institution_goes_to_the_admin_queue()
    {
        var incident = new Incident();
        var entry = Service().AddCreated(incident, "citizen-1", routedTo: null);
        Assert.Null(entry.ToInstitutionId);
    }

    [Fact]
    public void Status_change_keeps_old_and_new_status_and_a_trimmed_note()
    {
        var incident = new Incident();
        var entry = Service().AddStatusChanged(incident, IncidentStatus.UnderReview, IncidentStatus.InProgress, "clerk-1", "  working on it  ");

        Assert.Equal(HistoryType.StatusChanged, entry.Type);
        Assert.Equal(IncidentStatus.UnderReview, entry.OldStatus);
        Assert.Equal(IncidentStatus.InProgress, entry.NewStatus);
        Assert.Equal("working on it", entry.Note);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_note_is_stored_as_null(string? note)
    {
        var entry = Service().AddStatusChanged(new Incident(), IncidentStatus.New, IncidentStatus.UnderReview, "clerk-1", note);
        Assert.Null(entry.Note);
    }

    [Fact]
    public void Transfer_resets_the_status_to_new_and_records_both_institutions()
    {
        var incident = new Incident { Status = IncidentStatus.InProgress };
        var entry = Service().AddTransferred(incident, fromInstitutionId: 1, toInstitutionId: 3, "clerk-1", "wrong district");

        Assert.Equal(HistoryType.Transferred, entry.Type);
        Assert.Equal(1, entry.FromInstitutionId);
        Assert.Equal(3, entry.ToInstitutionId);
        Assert.Equal(IncidentStatus.InProgress, entry.OldStatus);
        Assert.Equal(IncidentStatus.New, entry.NewStatus);
        Assert.Equal("wrong district", entry.Note);
    }

    [Fact]
    public void An_admin_assignment_has_no_source_institution()
    {
        var entry = Service().AddTransferred(new Incident(), fromInstitutionId: null, toInstitutionId: 2, "admin-1");
        Assert.Null(entry.FromInstitutionId);
        Assert.Equal(2, entry.ToInstitutionId);
    }

    [Fact]
    public void Entries_are_added_in_order()
    {
        var incident = new Incident();
        var service = Service();
        service.AddCreated(incident, "c", 1);
        service.AddStatusChanged(incident, IncidentStatus.New, IncidentStatus.UnderReview, "u");
        service.AddStatusChanged(incident, IncidentStatus.UnderReview, IncidentStatus.Solved, "u");

        Assert.Equal([HistoryType.Created, HistoryType.StatusChanged, HistoryType.StatusChanged], incident.History.Select(h => h.Type));
    }
}
