using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class GroupConfiguration : IEntityTypeConfiguration<Group>
{
  public void Configure(EntityTypeBuilder<Group> entityBuilder)
  {
    entityBuilder.UseXmin();
    entityBuilder.HasOne(group => group.Leader).WithMany().HasForeignKey(group => group.LeaderId).OnDelete(DeleteBehavior.Restrict);
    entityBuilder.HasMany(group => group.Members).WithOne().HasForeignKey(groupMember => groupMember.GroupId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.Navigation(group => group.Members).HasField("_groupMembers").UsePropertyAccessMode(PropertyAccessMode.Field);
    entityBuilder.Property(group => group.Code).HasMaxLength(6).IsRequired();
    entityBuilder.HasIndex(group => group.Code).IsUnique().HasFilter(SqlFilters.NotDeleted);
  }
}
