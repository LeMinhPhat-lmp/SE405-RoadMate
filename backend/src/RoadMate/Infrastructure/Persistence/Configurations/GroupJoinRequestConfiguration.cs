using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class GroupJoinRequestConfiguration : IEntityTypeConfiguration<GroupJoinRequest>
{
  public void Configure(EntityTypeBuilder<GroupJoinRequest> entityBuilder)
  {
    entityBuilder.UseXmin();
    entityBuilder.HasOne(joinRequest => joinRequest.Group)
      .WithMany()
      .HasForeignKey(joinRequest => joinRequest.GroupId)
      .OnDelete(DeleteBehavior.Cascade);
    entityBuilder.HasOne(joinRequest => joinRequest.Applicant)
      .WithMany()
      .HasForeignKey(joinRequest => joinRequest.ApplicantId)
      .OnDelete(DeleteBehavior.Restrict);
    entityBuilder.HasOne(joinRequest => joinRequest.ReviewedByUser)
      .WithMany()
      .HasForeignKey(joinRequest => joinRequest.ReviewedByUserId)
      .OnDelete(DeleteBehavior.SetNull);

    entityBuilder.Property(joinRequest => joinRequest.Message).HasMaxLength(GroupJoinRequest.MaxMessageLength);
    entityBuilder.Property(joinRequest => joinRequest.BikeSnapshot).HasMaxLength(GroupJoinRequest.MaxBikeSnapshotLength);
    entityBuilder.Property(joinRequest => joinRequest.RejectionReason).HasMaxLength(GroupJoinRequest.MaxRejectionReasonLength);

    entityBuilder.HasIndex(joinRequest => new { joinRequest.GroupId, joinRequest.ApplicantId })
      .IsUnique()
      .HasFilter("\"Status\" = 'pending'");
    entityBuilder.HasIndex(joinRequest => new { joinRequest.GroupId, joinRequest.Status, joinRequest.CreatedAt, joinRequest.Id });
    entityBuilder.HasIndex(joinRequest => new { joinRequest.ApplicantId, joinRequest.CreatedAt, joinRequest.Id });
  }
}
