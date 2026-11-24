using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Integration;

/// <summary>PROJECT_PLAN 6.6: a status-change notification keeps the status it announced; it does not follow the incident's later statuses.</summary>
[Collection(IntegrationCollection.Name)]
public class NotificationStatusTests(AppFactory factory)
{
    [Fact]
    public async Task Each_status_change_notification_keeps_its_own_status_in_the_list()
    {
        await using var scope = await AdminTestScope.CreateAsync(factory);
        var institution = await scope.AddInstitutionAsync("N");
        var staff = await scope.AddInstitutionUserAsync(institution.Id, "staff");
        var incident = await scope.AddIncidentAsync(institution.Id, IncidentStatus.UnderReview, "Moving");

        using (var provider = factory.Services.CreateScope())
        {
            var management = provider.ServiceProvider.GetRequiredService<IncidentManagementService>();
            Assert.True((await management.ChangeStatusAsync(incident.Id, institution.Id, staff.Id, IncidentStatus.InProgress, null, null)).Succeeded);
            Assert.True((await management.ChangeStatusAsync(incident.Id, institution.Id, staff.Id, IncidentStatus.Solved, null, null)).Succeeded);
        }

        var stored = await factory.WithDbAsync(db => db.Notifications.AsNoTracking()
            .Where(n => n.IncidentId == incident.Id && n.Type == NotificationType.StatusChanged).OrderBy(n => n.Id).Select(n => n.Status).ToListAsync());
        Assert.Equal([IncidentStatus.InProgress, IncidentStatus.Solved], stored);

        using var citizen = await HttpHelpers.SignedInClientAsync(factory, AppFactory.CitizenEmail, AppFactory.DemoPassword);
        var html = await (await citizen.GetAsync("/Notifications")).Content.ReadAsStringAsync();
        var texts = System.Net.WebUtility.HtmlDecode(html);
        var statuses = System.Text.RegularExpressions.Regex.Matches(texts, $@"#{incident.Id} numaralı [^<]*?durumu güncellendi: ([^\s<]+)").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(["Çözüldü", "İşlemde"], statuses);   // newest first: the older notification still says In progress
    }
}
