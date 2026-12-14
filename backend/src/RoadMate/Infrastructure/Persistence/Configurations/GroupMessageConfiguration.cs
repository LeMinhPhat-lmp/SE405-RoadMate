using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class GroupMessageConfiguration : IEntityTypeConfiguration<GroupMessage>
{
  public void Configure(EntityTypeBuilder<GroupMessage> entityBuilder)
  {
    entityBuilder.HasOne<Group>()
      .WithMany()
      .HasForeignKey(groupMessage => groupMessage.GroupId)
      .IsRequired(false)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasOne(groupMessage => groupMessage.Sender)
      .WithMany()
      .HasForeignKey(groupMessage => groupMessage.SenderId)
      .IsRequired(false);

    entityBuilder.HasOne(groupMessage => groupMessage.ReplyToMessage)
      .WithMany()
      .HasForeignKey(groupMessage => groupMessage.ReplyToMessageId)
      .OnDelete(DeleteBehavior.SetNull);

    entityBuilder.Property(groupMessage => groupMessage.Type).HasDefaultValue(GroupMessageType.Quick);
    entityBuilder.Property(groupMessage => groupMessage.Text).HasMaxLength(GroupMessage.MaxTextLength);
    entityBuilder.Property(groupMessage => groupMessage.QuickType).HasMaxLength(GroupMessage.MaxQuickTypeLength);
    entityBuilder.Property(groupMessage => groupMessage.MediaPath).HasMaxLength(GroupMessage.MaxMediaPathLength);
    entityBuilder.Property(groupMessage => groupMessage.PlaceName).HasMaxLength(GroupMessage.MaxPlaceNameLength);
    entityBuilder.Property(groupMessage => groupMessage.ClientId).HasMaxLength(GroupMessage.MaxClientIdLength);

    entityBuilder.HasIndex(groupMessage => groupMessage.CreatedAt);
    entityBuilder.HasIndex(groupMessage => new { groupMessage.GroupId, groupMessage.CreatedAt, groupMessage.Id });
    entityBuilder.HasIndex(groupMessage => new { groupMessage.GroupId, groupMessage.SenderId, groupMessage.ClientId })
      .IsUnique()
      .HasFilter("\"ClientId\" IS NOT NULL");
  }
}
