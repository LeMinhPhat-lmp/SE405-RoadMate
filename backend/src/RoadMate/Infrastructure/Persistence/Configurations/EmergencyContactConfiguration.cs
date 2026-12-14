using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class EmergencyContactConfiguration : IEntityTypeConfiguration<EmergencyContact>
{
  public void Configure(EntityTypeBuilder<EmergencyContact> entityBuilder)
  {
    entityBuilder.Property(emergencyContact => emergencyContact.Name).HasMaxLength(200).IsRequired();
    entityBuilder.Property(emergencyContact => emergencyContact.Phone).HasMaxLength(20).IsRequired();
    entityBuilder.Property(emergencyContact => emergencyContact.Relation).HasMaxLength(50);
    entityBuilder.HasOne(emergencyContact => emergencyContact.LinkedUser).WithMany().HasForeignKey(emergencyContact => emergencyContact.LinkedUserId).OnDelete(DeleteBehavior.SetNull);
    entityBuilder.HasIndex(emergencyContact => emergencyContact.Phone);
    entityBuilder.HasIndex(emergencyContact => new { emergencyContact.UserId, emergencyContact.Phone }).IsUnique().HasFilter(SqlFilters.NotDeleted);
  }
}
