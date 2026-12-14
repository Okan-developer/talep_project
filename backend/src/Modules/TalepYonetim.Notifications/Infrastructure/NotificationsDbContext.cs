using Microsoft.EntityFrameworkCore;
using TalepYonetim.Notifications.Domain;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.Notifications.Infrastructure;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public const string Schema = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("notifications");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).ValueGeneratedNever();
            entity.Property(n => n.Kind).HasConversion<string>().HasMaxLength(50).IsRequired();
            entity.Property(n => n.RequestNumber).HasMaxLength(20).IsRequired();
            entity.Property(n => n.RequestTitle).HasMaxLength(200).IsRequired();
            entity.Property(n => n.ActorName).HasMaxLength(200).IsRequired();
            entity.Ignore(n => n.IsRead);

            // the list: a user's own, newest first (R-7); the count: a user's unread ones (R-5)
            entity.HasIndex(n => new { n.RecipientId, n.OccurredAt }).IsDescending(false, true);
            entity.HasIndex(n => n.RecipientId).HasFilter("read_at IS NULL").HasDatabaseName("ix_notifications_unread");
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(SnakeCase.From(property.Name));
            }
        }
    }
}
