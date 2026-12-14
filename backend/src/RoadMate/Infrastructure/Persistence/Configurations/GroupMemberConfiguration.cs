using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class GroupMemberConfiguration : IEntityTypeConfiguration<GroupMember>
{
  public void Configure(EntityTypeBuilder<GroupMember> entityBuilder)
  {
    entityBuilder.HasOne(groupMember => groupMember.User).WithMany().HasForeignKey(groupMember => groupMember.UserId).IsRequired(false);
    entityBuilder.HasIndex(groupMember => new { groupMember.GroupId, groupMember.UserId }).IsUnique();
  }
}
