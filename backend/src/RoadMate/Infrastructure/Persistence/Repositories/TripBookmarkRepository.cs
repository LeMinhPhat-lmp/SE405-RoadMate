using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Social;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class TripBookmarkRepository(AppDbContext dbContext) : RepositoryBase<TripBookmark>(dbContext), ITripBookmarkRepository
{
  public async Task<bool> InsertIgnoreDuplicateAsync(TripBookmark tripBookmark, CancellationToken cancellationToken = default)
  {
    const string insertSql = """
      INSERT INTO "TripBookmarks" ("Id", "TripId", "UserId", "CreatedAt")
      VALUES (@id, @tripId, @userId, @createdAt)
      ON CONFLICT ("TripId", "UserId") DO NOTHING
      """;

    var affectedRowCount = await Db.Database.ExecuteSqlRawAsync(
      insertSql,
      [
        new NpgsqlParameter("id", tripBookmark.Id),
        new NpgsqlParameter("tripId", tripBookmark.TripId),
        new NpgsqlParameter("userId", tripBookmark.UserId),
        new NpgsqlParameter("createdAt", NpgsqlDbType.TimestampTz) { Value = tripBookmark.CreatedAt.UtcDateTime }
      ],
      cancellationToken);

    return affectedRowCount > 0;
  }

  public async Task<bool> DeleteIfExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default)
  {
    var affectedRowCount = await Set
      .Where(tripBookmark => tripBookmark.TripId == tripId && tripBookmark.UserId == userId)
      .ExecuteDeleteAsync(cancellationToken);

    return affectedRowCount > 0;
  }

  public Task<bool> ExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default) =>
    Set.AsNoTracking().AnyAsync(tripBookmark => tripBookmark.TripId == tripId && tripBookmark.UserId == userId, cancellationToken);
}
