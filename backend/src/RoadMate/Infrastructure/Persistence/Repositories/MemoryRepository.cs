using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class MemoryRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider) : SoftDeleteRepositoryBase<Memory>(dbContext, currentUser, timeProvider), IMemoryRepository
{
  public Task<Dictionary<Guid, List<string>>> ListCoverPathsAsync(List<Guid> tripIds, CancellationToken cancellationToken) =>
    PhotoPathsAsync(Db, tripIds, 1, cancellationToken);

  internal static async Task<Dictionary<Guid, List<string>>> PhotoPathsAsync(
    AppDbContext db, List<Guid> tripIds, int limit, CancellationToken cancellationToken)
  {
    if (tripIds.Count == 0) return [];
    return await db.Memories.AsNoTracking()
      .Where(m => tripIds.Contains(m.TripId) && m.Type == MemoryType.Photo && m.MediaPath != null)
      .GroupBy(m => m.TripId)
      .Select(g => new { TripId = g.Key, Paths = g.OrderBy(m => m.TakenAt).ThenBy(m => m.Id)
        .Take(limit).Select(m => m.MediaPath!).ToList() })
      .ToDictionaryAsync(row => row.TripId, row => row.Paths, cancellationToken);
  }

  public Task<Memory?> GetOwnedAsync(Guid memoryId, Guid ownerId, CancellationToken cancellationToken = default) =>
    Set.FirstOrDefaultAsync(memory => memory.Id == memoryId && Db.Trips.Any(trip => trip.Id == memory.TripId && trip.OwnerId == ownerId), cancellationToken);

  public const int MaxListByTripCount = 500;

  public async Task<IReadOnlyList<Memory>> ListByTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(memory => memory.TripId == tripId).OrderBy(memory => memory.TakenAt).ThenBy(memory => memory.Id).Take(MaxListByTripCount).ToListAsync(cancellationToken);

  public async Task<CursorPage<Memory>> ListByTripPageAsync(Guid tripId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    IQueryable<Memory> memoryQuery = Set.AsNoTracking().Where(memory => memory.TripId == tripId);

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      memoryQuery = memoryQuery.Where(memory => memory.TakenAt > cursorSortAt || (memory.TakenAt == cursorSortAt && memory.Id.CompareTo(cursorId) > 0));
    }

    var memories = await memoryQuery.OrderBy(memory => memory.TakenAt).ThenBy(memory => memory.Id).Take(normalizedLimit + 1).ToListAsync(cancellationToken);
    return CursorPagination.ToPage(memories, normalizedLimit, memory => new CursorPosition(memory.TakenAt, memory.Id));
  }

  public Task<bool> HasPhotoWithPathAsync(Guid tripId, string mediaPath, CancellationToken cancellationToken = default) =>
    Set.AsNoTracking().AnyAsync(memory => memory.TripId == tripId && memory.Type == MemoryType.Photo && memory.MediaPath == mediaPath, cancellationToken);
}
