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
    entityBuilder.HasOne<Trip>().WithMany().HasForeignKey(group => group.PlannedTripId).OnDelete(DeleteBehavior.SetNull);
    entityBuilder.HasMany(group => group.Members).WithOne().HasForeignKey(groupMember => groupMember.GroupId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.Navigation(group => group.Members).HasField("_groupMembers").UsePropertyAccessMode(PropertyAccessMode.Field);
    entityBuilder.Property(group => group.Code).HasMaxLength(6).IsRequired();
    entityBuilder.Property(group => group.Description).HasMaxLength(Group.MaxDescriptionLength);
    entityBuilder.Property(group => group.CoverMediaPath).HasMaxLength(Group.MaxCoverMediaPathLength);
    entityBuilder.Property(group => group.OriginName).HasMaxLength(Group.MaxPlaceNameLength);
    entityBuilder.Property(group => group.DestName).HasMaxLength(Group.MaxPlaceNameLength);
    entityBuilder.Property(group => group.TagsCsv).HasMaxLength(GroupTags.MaxTagsCsvLength);
    entityBuilder.Property(group => group.MaxMembers).HasDefaultValue(Group.DefaultMaxMembers);
    entityBuilder.Property(group => group.RequiresApproval).HasDefaultValue(true);
    entityBuilder.HasIndex(group => group.Code).IsUnique().HasFilter(SqlFilters.NotDeleted);
    entityBuilder.HasIndex(group => group.Status).HasFilter("\"Status\" = 'riding' AND \"DeletedAt\" IS NULL");
    entityBuilder.HasIndex(group => new { group.Visibility, group.Status, group.DepartAt });
    entityBuilder.HasIndex(group => new { group.Visibility, group.Status, group.CreatedAt, group.Id });
  }
}
