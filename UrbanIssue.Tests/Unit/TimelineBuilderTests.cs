using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Tests.Unit;

public class TimelineBuilderTests
{
    private static readonly DateTime Start = new(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);

    private static (Incident Incident, Institution Mbb, Institution Yunusemre) Build()
    {
        var mbb = new Institution { Id = 1, Name = "Manisa Büyükşehir Belediyesi" };
        var yunusemre = new Institution { Id = 2, Name = "Yunusemre Belediyesi" };
        var citizen = new ApplicationUser { Id = "c1", FullName = "Elif Yılmaz" };
        var clerk = new ApplicationUser { Id = "u1", FullName = "Ahmet Demir", InstitutionId = 1, Institution = mbb };

        var incident = new Incident { Id = 5, CitizenId = "c1", RoutedVia = RoutingSource.CategoryDefault };
        incident.History.Add(new IncidentHistory { Id = 1, Type = HistoryType.Created, User = citizen, UserId = "c1", ToInstitution = mbb, ToInstitutionId = 1, CreatedAt = Start });
        incident.History.Add(new IncidentHistory { Id = 2, Type = HistoryType.Transferred, User = clerk, UserId = "u1", FromInstitution = mbb, FromInstitutionId = 1, ToInstitution = yunusemre, ToInstitutionId = 2, Note = "wrong district", CreatedAt = Start.AddHours(1) });
        incident.History.Add(new IncidentHistory { Id = 3, Type = HistoryType.StatusChanged, User = clerk, UserId = "u1", OldStatus = IncidentStatus.New, NewStatus = IncidentStatus.UnderReview, CreatedAt = Start.AddHours(2) });
        incident.History.Add(new IncidentHistory { Id = 4, Type = HistoryType.StatusChanged, User = clerk, UserId = "u1", OldStatus = IncidentStatus.Solved, NewStatus = IncidentStatus.InProgress, Note = "reopened", CreatedAt = Start.AddHours(3) });
        return (incident, mbb, yunusemre);
    }

    [Fact]
    public void Items_are_newest_first()
    {
        var (incident, _, _) = Build();
        var timeline = TimelineBuilder.Build(incident, new FakeLocalizer(), showNotes: true);
        Assert.Equal(4, timeline.Items.Count);
        Assert.Equal(Start.AddHours(3), timeline.Items[0].At);
        Assert.Equal(Start, timeline.Items[^1].At);
    }

    [Fact]
    public void Created_entry_names_the_routed_institution_and_the_coordinator_reason()
    {
        var (incident, _, _) = Build();
        var created = TimelineBuilder.Build(incident, new FakeLocalizer(), true).Items[^1];

        Assert.Equal("blue", created.Tone);
        Assert.Contains("History_RoutedTo", created.SubText);
        Assert.Contains("History_ViaDefault", created.SubText);
        Assert.Null(created.Actor); // the citizen is not repeated on the first line
    }

    [Fact]
    public void Created_entry_without_institution_says_unrouted()
    {
        var incident = new Incident { CitizenId = "c1" };
        incident.History.Add(new IncidentHistory { Type = HistoryType.Created, CreatedAt = Start });
        var created = TimelineBuilder.Build(incident, new FakeLocalizer(), true).Items.Single();
        Assert.Equal("History_Unrouted", created.SubText);
    }

    [Fact]
    public void Transfer_shows_both_institutions_and_the_actor()
    {
        var (incident, _, _) = Build();
        var transfer = TimelineBuilder.Build(incident, new FakeLocalizer(), true).Items.Single(i => i.Icon == "bi-arrow-left-right");

        Assert.Equal("History_Transferred", transfer.Title);
        Assert.Equal("Manisa Büyükşehir Belediyesi → ", transfer.SubText);
        Assert.Equal("Yunusemre Belediyesi", transfer.SubStrong);
        Assert.Equal("Manisa Büyükşehir Belediyesi", transfer.Actor);
        Assert.Equal("wrong district", transfer.Note);
    }

    [Fact]
    public void Admin_assignment_has_no_source_institution()
    {
        var incident = new Incident { CitizenId = "c1" };
        incident.History.Add(new IncidentHistory
        {
            Type = HistoryType.Transferred,
            ToInstitution = new Institution { Name = "MASKİ" },
            User = new ApplicationUser { Id = "admin", FullName = "Admin" },
            CreatedAt = Start
        });
        var item = TimelineBuilder.Build(incident, new FakeLocalizer(), true).Items.Single();

        Assert.Equal("History_AdminAssigned", item.Title);
        Assert.Null(item.SubText);
        Assert.Equal("MASKİ", item.SubStrong);
        Assert.Equal("Role_SuperAdmin", item.Actor);
    }

    [Fact]
    public void Automatic_review_has_an_explanation_and_reopening_has_its_own_title()
    {
        var (incident, _, _) = Build();
        var items = TimelineBuilder.Build(incident, new FakeLocalizer(), true).Items;

        var review = items.Single(i => i.Icon == "bi-eye");
        Assert.Equal("History_UnderReviewAuto", review.SubText);
        Assert.Equal("violet", review.Tone);

        var reopened = items[0];
        Assert.Equal("History_Reopened", reopened.Title);
        Assert.Equal("sun", reopened.Tone);
    }

    [Fact]
    public void Notes_are_hidden_for_the_public_view()
    {
        var (incident, _, _) = Build();
        var items = TimelineBuilder.Build(incident, new FakeLocalizer(), showNotes: false).Items;
        Assert.All(items, i => Assert.Null(i.Note));
    }
}
