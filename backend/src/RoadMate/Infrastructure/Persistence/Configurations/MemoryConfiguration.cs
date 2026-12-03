using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class MemoryConfiguration : IEntityTypeConfiguration<Memory>
{
  public void Configure(EntityTypeBuilder<Memory> entityBuilder)
  {
    entityBuilder.HasOne(memory => memory.Trip).WithMany().HasForeignKey(memory => memory.TripId);
    entityBuilder.HasIndex(memory => new { memory.TripId, memory.TakenAt, memory.Id });
  }
}
