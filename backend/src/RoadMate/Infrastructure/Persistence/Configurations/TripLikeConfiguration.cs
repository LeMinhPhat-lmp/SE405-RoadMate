using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Social;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public sealed class TripLikeConfiguration : IEntityTypeConfiguration<TripLike>
{
  public void Configure(EntityTypeBuilder<TripLike> entityBuilder)
  {
    entityBuilder.HasOne(tripLike => tripLike.Trip)
      .WithMany()
      .HasForeignKey(tripLike => tripLike.TripId)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasOne(tripLike => tripLike.User)
      .WithMany()
      .HasForeignKey(tripLike => tripLike.UserId)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasIndex(tripLike => new { tripLike.TripId, tripLike.UserId }).IsUnique();
    entityBuilder.HasIndex(tripLike => new { tripLike.UserId, tripLike.CreatedAt, tripLike.Id });
  }
}
