using Microsoft.EntityFrameworkCore;
using Npgsql;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class GroupMemberLocationWriter(AppDbContext dbContext) : IGroupMemberLocationWriter
{
  public async Task UpdateAsync(Guid groupId, Guid userId, GeoPoint location, int? batteryLevel, DateTimeOffset reportedAt, CancellationToken cancellationToken = default) =>
    await dbContext.Database.ExecuteSqlRawAsync("""
      UPDATE "GroupMembers" SET "LastLat"=@lat,"LastLng"=@lng,"LastBattery"=@bat,"LocationUpdatedAt"=@now WHERE "GroupId"=@g AND "UserId"=@u
      """,
    [
      new NpgsqlParameter("lat", location.Lat), new NpgsqlParameter("lng", location.Lng), new NpgsqlParameter("bat", (object?)batteryLevel ?? DBNull.Value),
      new NpgsqlParameter("now", reportedAt.UtcDateTime), new NpgsqlParameter("g", groupId), new NpgsqlParameter("u", userId),
    ], cancellationToken);
}
