using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Social;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public sealed class TripBookmarkConfiguration : IEntityTypeConfiguration<TripBookmark>
{
  public void Configure(EntityTypeBuilder<TripBookmark> entityBuilder)
  {
    entityBuilder.HasOne(tripBookmark => tripBookmark.Trip)
      .WithMany()
      .HasForeignKey(tripBookmark => tripBookmark.TripId)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasOne(tripBookmark => tripBookmark.User)
      .WithMany()
      .HasForeignKey(tripBookmark => tripBookmark.UserId)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasIndex(tripBookmark => new { tripBookmark.TripId, tripBookmark.UserId }).IsUnique();
    entityBuilder.HasIndex(tripBookmark => new { tripBookmark.UserId, tripBookmark.CreatedAt, tripBookmark.Id });
  }
}
