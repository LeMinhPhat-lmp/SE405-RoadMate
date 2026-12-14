using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

/// <summary>Set-based writes for the hot path (no aggregate, no change tracker).</summary>
public class TripTelemetryStore(AppDbContext dbContext) : ITripTelemetryWriter, ITripPointReader
{
  public async Task<int> AppendPointsAsync(Guid tripId, IReadOnlyList<TripPointSample> pointSamples, CancellationToken cancellationToken = default)
  {
    if (pointSamples.Count == 0) return 0;
    // One statement for the whole batch; ON CONFLICT makes an app retry of the same batch harmless.
    const string insertSql = """
      INSERT INTO "TripPoints" ("Id","TripId","Lat","Lng","Speed","Altitude","Battery","RecordedAt")
      SELECT gen_random_uuid(), @trip, t.lat, t.lng, t.speed, t.alt, t.bat, t.rec
      FROM unnest(@lat, @lng, @speed, @alt, @bat, @rec) AS t(lat, lng, speed, alt, bat, rec)
      ON CONFLICT ("TripId","RecordedAt") DO NOTHING
      """;
    return await dbContext.Database.ExecuteSqlRawAsync(insertSql,
    [
      new NpgsqlParameter("trip", tripId),
      new NpgsqlParameter("lat", NpgsqlDbType.Array | NpgsqlDbType.Double) { Value = pointSamples.Select(pointSample => pointSample.Lat).ToArray() },
      new NpgsqlParameter("lng", NpgsqlDbType.Array | NpgsqlDbType.Double) { Value = pointSamples.Select(pointSample => pointSample.Lng).ToArray() },
      new NpgsqlParameter("speed", NpgsqlDbType.Array | NpgsqlDbType.Double) { Value = pointSamples.Select(pointSample => pointSample.Speed).ToArray() },
      new NpgsqlParameter("alt", NpgsqlDbType.Array | NpgsqlDbType.Double) { Value = pointSamples.Select(pointSample => pointSample.Altitude).ToArray() },
      new NpgsqlParameter("bat", NpgsqlDbType.Array | NpgsqlDbType.Integer) { Value = pointSamples.Select(pointSample => pointSample.Battery).ToArray() },
      new NpgsqlParameter("rec", NpgsqlDbType.Array | NpgsqlDbType.TimestampTz) { Value = pointSamples.Select(pointSample => pointSample.RecordedAt.UtcDateTime).ToArray() },
    ], cancellationToken);
  }

  /// <summary>
  /// Atomic "latest position wins": a single UPSERT guarded by <c>ReportedAt &lt;= @reported</c>. Same rule as <c>Trip.ApplyLivePosition</c>
  /// (equal timestamps are applied). When an older sample loses, only the receive clock (lost-signal timer) is refreshed.
  /// </summary>
  public async Task<bool> UpsertLiveIfNewerAsync(TripLiveUpdate liveUpdate, CancellationToken cancellationToken = default)
  {
    const string upsertSql = """
      INSERT INTO "TripLives" ("Id","TripId","Lat","Lng","Speed","Battery","NetworkOk","ReportedAt","UpdatedAt")
      VALUES (gen_random_uuid(), @trip, @lat, @lng, @speed, @bat, @net, @reported, @received)
      ON CONFLICT ("TripId") DO UPDATE SET "Lat"=EXCLUDED."Lat","Lng"=EXCLUDED."Lng","Speed"=EXCLUDED."Speed",
        "Battery"=COALESCE(EXCLUDED."Battery","TripLives"."Battery"),"NetworkOk"=EXCLUDED."NetworkOk",
        "ReportedAt"=EXCLUDED."ReportedAt","UpdatedAt"=GREATEST("TripLives"."UpdatedAt", EXCLUDED."UpdatedAt")
      WHERE "TripLives"."ReportedAt" <= EXCLUDED."ReportedAt"
      """;
    var affectedRowCount = await dbContext.Database.ExecuteSqlRawAsync(upsertSql,
    [
      new NpgsqlParameter("trip", liveUpdate.TripId), new NpgsqlParameter("lat", liveUpdate.Location.Lat), new NpgsqlParameter("lng", liveUpdate.Location.Lng),
      new NpgsqlParameter("speed", (object?)liveUpdate.Speed ?? DBNull.Value), new NpgsqlParameter("bat", (object?)liveUpdate.Battery ?? DBNull.Value),
      new NpgsqlParameter("net", liveUpdate.NetworkOk), new NpgsqlParameter("reported", liveUpdate.ReportedAt.UtcDateTime), new NpgsqlParameter("received", liveUpdate.ReceivedAt.UtcDateTime),
    ], cancellationToken);
    if (affectedRowCount > 0) return true;
    await dbContext.Database.ExecuteSqlRawAsync("""UPDATE "TripLives" SET "UpdatedAt"=GREATEST("UpdatedAt", @received) WHERE "TripId"=@trip""",
      [new NpgsqlParameter("received", liveUpdate.ReceivedAt.UtcDateTime), new NpgsqlParameter("trip", liveUpdate.TripId)], cancellationToken);
    return false;
  }

  public async Task<IReadOnlyList<TripPointSample>> ListAsync(Guid tripId, CancellationToken cancellationToken = default) =>
    await dbContext.TripPoints.AsNoTracking().Where(tripPoint => tripPoint.TripId == tripId).OrderBy(tripPoint => tripPoint.RecordedAt)
      .Select(tripPoint => new TripPointSample(tripPoint.Lat, tripPoint.Lng, tripPoint.Speed, tripPoint.Altitude, tripPoint.Battery, tripPoint.RecordedAt)).ToListAsync(cancellationToken);

  public IAsyncEnumerable<TripPointSample> StreamAsync(Guid tripId, CancellationToken cancellationToken = default) =>
    dbContext.TripPoints.AsNoTracking().Where(tripPoint => tripPoint.TripId == tripId).OrderBy(tripPoint => tripPoint.RecordedAt)
      .Select(tripPoint => new TripPointSample(tripPoint.Lat, tripPoint.Lng, tripPoint.Speed, tripPoint.Altitude, tripPoint.Battery, tripPoint.RecordedAt)).AsAsyncEnumerable();

  public async Task<IReadOnlyList<TripPointSample>> LastAsync(Guid tripId, int count, CancellationToken cancellationToken = default) =>
    (await dbContext.TripPoints.AsNoTracking().Where(tripPoint => tripPoint.TripId == tripId).OrderByDescending(tripPoint => tripPoint.RecordedAt).Take(count)
      .Select(tripPoint => new TripPointSample(tripPoint.Lat, tripPoint.Lng, tripPoint.Speed, tripPoint.Altitude, tripPoint.Battery, tripPoint.RecordedAt)).ToListAsync(cancellationToken)).AsEnumerable().Reverse().ToList();
}
