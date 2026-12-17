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
    entityBuilder.Property(user => user.Name).HasMaxLength(200).IsRequired();
    entityBuilder.Property(user => user.Email).HasMaxLength(320);
    entityBuilder.Property(user => user.Phone).HasMaxLength(20);
    entityBuilder.Property(user => user.AvatarUrl).HasMaxLength(512);
    entityBuilder.Property(user => user.BloodType).HasMaxLength(20);
    entityBuilder.Property(user => user.MedicalNotes).HasMaxLength(500);
    entityBuilder.Property(user => user.VehicleType).HasMaxLength(100);
    entityBuilder.Property(user => user.PlateNumber).HasMaxLength(30);
    entityBuilder.Property(user => user.Language).HasMaxLength(16).IsRequired();
    entityBuilder.Property(user => user.Theme).HasMaxLength(32).IsRequired();
    entityBuilder.Property(user => user.FcmToken).HasMaxLength(512);
    entityBuilder.Property(user => user.Role).HasDefaultValue(UserRole.User).IsRequired();
    entityBuilder.Property(user => user.IsBanned).HasDefaultValue(false).IsRequired();
    entityBuilder.Property(user => user.BanReason).HasMaxLength(500);
    entityBuilder.HasIndex(user => user.FirebaseUid).IsUnique().HasFilter(SqlFilters.NotDeleted);
    entityBuilder.HasIndex(user => user.Email).IsUnique().HasFilter(SqlFilters.NotDeleted);
    entityBuilder.HasIndex(user => user.Phone);
    entityBuilder.HasIndex(user => new { user.Role, user.CreatedAt, user.Id });
    entityBuilder.HasIndex(user => user.IsBanned);
    entityBuilder.HasMany(user => user.Contacts).WithOne().HasForeignKey(emergencyContact => emergencyContact.UserId);
    entityBuilder.Navigation(user => user.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
  }
}
