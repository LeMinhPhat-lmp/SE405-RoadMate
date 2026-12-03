using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class TripConfiguration : IEntityTypeConfiguration<Trip>
{
  public void Configure(EntityTypeBuilder<Trip> entityBuilder)
  {
    entityBuilder.UseXmin();
    entityBuilder.HasOne(trip => trip.Owner).WithMany().HasForeignKey(trip => trip.OwnerId);
    entityBuilder.HasOne(trip => trip.Group).WithMany().HasForeignKey(trip => trip.GroupId).OnDelete(DeleteBehavior.SetNull);
    entityBuilder.HasMany(trip => trip.Waypoints).WithOne().HasForeignKey(waypoint => waypoint.TripId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.HasMany(trip => trip.Recipients).WithOne().HasForeignKey(recipient => recipient.TripId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.HasOne(trip => trip.Live).WithOne().HasForeignKey<TripLive>(tripLive => tripLive.TripId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.HasOne(trip => trip.Stats).WithOne().HasForeignKey<TripStats>(tripStats => tripStats.TripId).OnDelete(DeleteBehavior.Cascade);
    entityBuilder.Navigation(trip => trip.Waypoints).UsePropertyAccessMode(PropertyAccessMode.Field);
    entityBuilder.Navigation(trip => trip.Recipients).UsePropertyAccessMode(PropertyAccessMode.Field);
    entityBuilder.Property(trip => trip.Title).HasMaxLength(200);
    entityBuilder.HasIndex(trip => trip.TrackingToken).IsUnique();
    entityBuilder.HasIndex(trip => new { trip.OwnerId, trip.CreatedAt, trip.Id });
    entityBuilder.HasIndex(trip => new { trip.OwnerId, trip.Status, trip.CreatedAt, trip.Id });
  }
}
