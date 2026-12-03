using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class TripAlertRecipientConfiguration : IEntityTypeConfiguration<TripAlertRecipient>
{
  public void Configure(EntityTypeBuilder<TripAlertRecipient> entityBuilder)
  {
    entityBuilder.HasOne(recipient => recipient.Contact).WithMany().HasForeignKey(recipient => recipient.ContactId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.HasIndex(recipient => new { recipient.TripId, recipient.ContactId }).IsUnique();
  }
}
