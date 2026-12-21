using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Notifications.Domain;
using Ridesharing.Monolith.Notifications.Infrastructure.Postgres.Tables;

namespace Ridesharing.Monolith.Notifications.Infrastructure.Postgres;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<SentNotificationEntity> SentNotifications => Set<SentNotificationEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("notifications");
        modelBuilder.ApplyConfiguration(new SentNotificationTableConfiguration());
    }
}
