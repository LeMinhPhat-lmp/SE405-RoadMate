using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class AlertAckConfiguration : IEntityTypeConfiguration<AlertAck>
{
  public void Configure(EntityTypeBuilder<AlertAck> entityBuilder)
  {
    entityBuilder.HasOne(alertAck => alertAck.Contact).WithMany().HasForeignKey(alertAck => alertAck.ContactId);
    entityBuilder.Property(alertAck => alertAck.Token).HasMaxLength(64).IsRequired();
    entityBuilder.HasIndex(alertAck => alertAck.Token).IsUnique();
    entityBuilder.HasIndex(alertAck => new { alertAck.AlertId, alertAck.ContactId }).IsUnique();
  }
}
