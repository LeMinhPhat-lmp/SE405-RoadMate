using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

/// <summary>Outbox table. The unique key makes planning idempotent; the (Status, NextAttemptAt) index serves the claim query.</summary>
public class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
  public void Configure(EntityTypeBuilder<NotificationDelivery> entityBuilder)
  {
    entityBuilder.HasOne(delivery => delivery.Contact).WithMany().HasForeignKey(delivery => delivery.ContactId).OnDelete(DeleteBehavior.SetNull);
    entityBuilder.Property(delivery => delivery.Error).HasMaxLength(500);
    entityBuilder.Property(delivery => delivery.LockedBy).HasMaxLength(100);
    entityBuilder.Property(delivery => delivery.ProviderMessageId).HasMaxLength(200);
    entityBuilder.HasIndex(delivery => new { delivery.AlertId, delivery.ContactId, delivery.Channel, delivery.Kind, delivery.Sequence }).IsUnique();
    entityBuilder.HasIndex(delivery => new { delivery.Status, delivery.NextAttemptAt });
  }
}
