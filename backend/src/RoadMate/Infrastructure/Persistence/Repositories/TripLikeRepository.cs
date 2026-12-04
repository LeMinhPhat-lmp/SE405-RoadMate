using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Social;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class TripLikeRepository(AppDbContext dbContext) : RepositoryBase<TripLike>(dbContext), ITripLikeRepository
{
  public async Task<bool> InsertIgnoreDuplicateAsync(TripLike tripLike, CancellationToken cancellationToken = default)
  {
    const string insertSql = """
      INSERT INTO "TripLikes" ("Id", "TripId", "UserId", "CreatedAt")
      VALUES (@id, @tripId, @userId, @createdAt)
      ON CONFLICT ("TripId", "UserId") DO NOTHING
      """;

    var affectedRowCount = await Db.Database.ExecuteSqlRawAsync(
      insertSql,
      [
        new NpgsqlParameter("id", tripLike.Id),
        new NpgsqlParameter("tripId", tripLike.TripId),
        new NpgsqlParameter("userId", tripLike.UserId),
        new NpgsqlParameter("createdAt", NpgsqlDbType.TimestampTz) { Value = tripLike.CreatedAt.UtcDateTime }
      ],
      cancellationToken);

    return affectedRowCount > 0;
  }

  public async Task<bool> DeleteIfExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default)
  {
    var affectedRowCount = await Set
      .Where(tripLike => tripLike.TripId == tripId && tripLike.UserId == userId)
      .ExecuteDeleteAsync(cancellationToken);

    return affectedRowCount > 0;
  }

  public Task<bool> ExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default) =>
    Set.AsNoTracking().AnyAsync(tripLike => tripLike.TripId == tripId && tripLike.UserId == userId, cancellationToken);
}
