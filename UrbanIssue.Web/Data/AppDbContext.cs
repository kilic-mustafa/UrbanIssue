using UrbanIssue.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Institution> Institutions => Set<Institution>();
    public DbSet<AssistantTurn> AssistantTurns => Set<AssistantTurn>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<DistrictSubscription> DistrictSubscriptions => Set<DistrictSubscription>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<District> Districts => Set<District>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<RoutingRule> RoutingRules => Set<RoutingRule>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentPhoto> IncidentPhotos => Set<IncidentPhoto>();
    public DbSet<IncidentHistory> IncidentHistories => Set<IncidentHistory>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Support> Supports => Set<Support>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<AssistantTurn>().HasIndex(t => new { t.UserId, t.Id });
        b.Entity<DistrictSubscription>().HasOne(s => s.User).WithOne()
            .HasForeignKey<DistrictSubscription>(s => s.UserId);
        b.Entity<Announcement>().HasIndex(a => a.DemoKey).IsUnique();
        b.Entity<Announcement>().HasIndex(a => new { a.Withdrawn, a.EndsAt });

        b.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PhotoPath).HasMaxLength(260);
            e.Property(x => x.PreferredLanguage).HasMaxLength(5).IsRequired().HasDefaultValue("tr");
            e.HasOne(x => x.Institution).WithMany(x => x.Users).HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.InstitutionId);
        });

        b.Entity<Institution>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.ContactEmail).HasMaxLength(256);
            e.Property(x => x.ContactPhone).HasMaxLength(30);
            e.Property(x => x.LogoPath).HasMaxLength(300);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<City>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<District>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.City).WithMany(x => x.Districts).HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CityId, x.Name }).IsUnique();
        });

        b.Entity<Category>(e =>
        {
            e.Property(x => x.NameTr).HasMaxLength(80).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(80).IsRequired();
            e.Property(x => x.Icon).HasMaxLength(50).IsRequired();
            e.Property(x => x.ColorKey).HasMaxLength(20).IsRequired();
            e.HasOne(x => x.DefaultInstitution).WithMany().HasForeignKey(x => x.DefaultInstitutionId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<RoutingRule>(e =>
        {
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.District).WithMany().HasForeignKey(x => x.DistrictId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Institution).WithMany(x => x.RoutingRules).HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);

            // One rule per (category, city, district, road class). NULLs count as equal (PostgreSQL 15+).
            e.HasIndex(x => new { x.CategoryId, x.CityId, x.DistrictId, x.RoadClass })
                .IsUnique()
                .AreNullsDistinct(false);
            e.HasIndex(x => x.InstitutionId);
        });

        b.Entity<Incident>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(3000).IsRequired();
            e.Property(x => x.Address).HasMaxLength(300).IsRequired();
            e.Property(x => x.FeedbackComment).HasMaxLength(500);
            e.Property(x => x.Summary).HasMaxLength(200);
            e.Property(x => x.Priority).HasDefaultValue(IncidentPriority.Normal).HasSentinel(IncidentPriority.Normal);
            e.HasOne(x => x.Citizen).WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Institution).WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.District).WithMany().HasForeignKey(x => x.DistrictId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Incidents_Rating", "\"Rating\" IS NULL OR (\"Rating\" BETWEEN 1 AND 5)"));

            e.HasIndex(x => new { x.InstitutionId, x.Status });
            e.HasIndex(x => x.CitizenId);
            e.HasIndex(x => new { x.IsPublic, x.CreatedAt });
            e.HasIndex(x => new { x.CityId, x.DistrictId });
        });

        b.Entity<IncidentPhoto>(e =>
        {
            e.Property(x => x.FilePath).HasMaxLength(300).IsRequired();
            e.HasOne(x => x.Incident).WithMany(x => x.Photos).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.IncidentId);
        });

        b.Entity<IncidentHistory>(e =>
        {
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne(x => x.Incident).WithMany(x => x.History).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.FromInstitution).WithMany().HasForeignKey(x => x.FromInstitutionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToInstitution).WithMany().HasForeignKey(x => x.ToInstitutionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.IncidentId);
        });

        b.Entity<Message>(e =>
        {
            e.Property(x => x.Body).HasMaxLength(1000).IsRequired();
            e.HasOne(x => x.Incident).WithMany(x => x.Messages).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.IncidentId);
        });

        b.Entity<Comment>(e =>
        {
            e.Property(x => x.Body).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.Incident).WithMany(x => x.Comments).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.IncidentId);
        });

        b.Entity<Support>(e =>
        {
            e.HasKey(x => new { x.IncidentId, x.UserId });
            e.HasOne(x => x.Incident).WithMany(x => x.Supports).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Notification>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Incident).WithMany(x => x.Notifications).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.IsRead });
        });

        b.Entity<ContactMessage>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(150).IsRequired();
            e.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        });
    }
}
