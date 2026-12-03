using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
  public void Configure(EntityTypeBuilder<User> entityBuilder)
  {
    entityBuilder.UseXmin();
    entityBuilder.Property(user => user.FirebaseUid).HasMaxLength(128).IsRequired();
    entityBuilder.HasIndex(user => user.FirebaseUid).IsUnique().HasFilter(SqlFilters.NotDeleted);
    entityBuilder.HasIndex(user => user.Email).IsUnique().HasFilter(SqlFilters.NotDeleted);
    entityBuilder.HasIndex(user => user.Phone);
    entityBuilder.HasMany(user => user.Contacts).WithOne().HasForeignKey(emergencyContact => emergencyContact.UserId);
    entityBuilder.Navigation(user => user.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
  }
}
