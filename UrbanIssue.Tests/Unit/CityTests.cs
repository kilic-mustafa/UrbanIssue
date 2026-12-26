using Microsoft.EntityFrameworkCore;
using UrbanIssue.Tests.Infrastructure;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Tests.Unit;

public class CityTests
{
    [Theory]
    [InlineData("İZMİR caddesinde çukur var", "Roads & Potholes")]
    [InlineData("A street light is broken", "Street Lighting")]
    [InlineData("SU KAÇAĞI", "Water & Sewerage")]
    [InlineData("Gürültü şikayeti", "Noise")]
    [InlineData("Çöp alınmamış", "Rubbish & Waste")]
    public void Matches_active_category_by_name_instead_of_legacy_id(string text, string name)
    {
        var inactive = new Category { Id = 1, NameEn = name, IsActive = false };
        var active = new Category { Id = 508, NameEn = name };
        Assert.Same(active, UrbanAssistant.Match(text, [inactive, active]));
        Assert.Null(UrbanAssistant.Match(text, [inactive]));
        Assert.Null(UrbanAssistant.Match("?", [active]));
    }

    [Fact]
    public void Notice_text_does_not_need_an_incident()
    {
        var n = new Notification { Type = NotificationType.Announcement,
            Announcement = new Announcement { Title = "Bus 42", Body = "Diversion" } };
        Assert.Contains("Bus 42", NotificationTextBuilder.Text(n, true, false, new FakeLocalizer()));
        Assert.Equal("bi-megaphone-fill", NotificationTextBuilder.Look(n.Type).Icon);
    }

    [Fact]
    public void Subscription_has_one_user_key_and_no_shadow_columns()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost").Options);
        var entity = db.Model.FindEntityType(typeof(DistrictSubscription))!;
        Assert.Equal("UserId", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
        Assert.DoesNotContain(entity.GetProperties(), p => p.IsShadowProperty());
        Assert.Contains("Announcements", db.Database.GenerateCreateScript());
        var sql = CityService.ResolutionQuery(db, DateTime.UtcNow, 51).ToQueryString();
        Assert.Contains("GROUP BY", sql);
        Assert.Contains("IsPublic", sql);
        Assert.Contains("SolvedAt", sql);
    }
}
