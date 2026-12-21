using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ridesharing.Monolith.Notifications.Domain;

namespace Ridesharing.Monolith.Notifications.Infrastructure.Postgres.Tables;

public sealed class SentNotificationTableConfiguration : IEntityTypeConfiguration<SentNotificationEntity>
{
    public void Configure(EntityTypeBuilder<SentNotificationEntity> builder)
    {
        builder.ToTable("sent_notifications");

        // One email per event and recipient; the key also rejects concurrent duplicates.
        builder.HasKey(x => new { x.EventId, x.RecipientId });

        builder.Property(x => x.EventId)
            .HasColumnName("event_id");

        builder.Property(x => x.RecipientId)
            .HasColumnName("recipient_id");

        // Stored as text so the table stays readable and enum reordering can't corrupt data.
        builder.Property(x => x.Type)
            .HasColumnName("type")
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.SentAtUtc)
            .HasColumnName("sent_at_utc")
            .IsRequired();
    }
}
