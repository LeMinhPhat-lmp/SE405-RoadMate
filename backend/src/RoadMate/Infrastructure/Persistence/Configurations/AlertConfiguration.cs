using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
  public void Configure(EntityTypeBuilder<Alert> entityBuilder)
  {
    entityBuilder.UseXmin();
    entityBuilder.HasOne(alert => alert.Trip).WithMany().HasForeignKey(alert => alert.TripId).IsRequired(false);
    entityBuilder.HasOne(alert => alert.User).WithMany().HasForeignKey(alert => alert.UserId).IsRequired(false);
    entityBuilder.HasMany(alert => alert.Deliveries).WithOne(delivery => delivery.Alert).HasForeignKey(delivery => delivery.AlertId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.HasMany(alert => alert.Acks).WithOne(acknowledgment => acknowledgment.Alert).HasForeignKey(acknowledgment => acknowledgment.AlertId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.Navigation(alert => alert.Deliveries).UsePropertyAccessMode(PropertyAccessMode.Field);
    entityBuilder.Navigation(alert => alert.Acks).HasField("_acknowledgments").UsePropertyAccessMode(PropertyAccessMode.Field);
    entityBuilder.Property(alert => alert.ClientId).HasMaxLength(100).IsRequired();
    entityBuilder.Property(alert => alert.LockedBy).HasMaxLength(100);
    entityBuilder.HasIndex(alert => new { alert.UserId, alert.ClientId }).IsUnique();
    entityBuilder.HasIndex(alert => new { alert.TripId, alert.CreatedAt, alert.Id });
    entityBuilder.HasIndex(alert => new { alert.Status, alert.NextRepeatAt });
  }
}
