using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class GroupMessageConfiguration : IEntityTypeConfiguration<GroupMessage>
{
  public void Configure(EntityTypeBuilder<GroupMessage> entityBuilder)
  {
    entityBuilder.HasOne(groupMessage => groupMessage.Sender).WithMany().HasForeignKey(groupMessage => groupMessage.SenderId);
    entityBuilder.HasIndex(groupMessage => new { groupMessage.GroupId, groupMessage.CreatedAt, groupMessage.Id });
  }
}
