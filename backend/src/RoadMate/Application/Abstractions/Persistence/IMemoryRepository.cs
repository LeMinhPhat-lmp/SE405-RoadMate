using RoadMate.Application.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IMemoryRepository : IGenericRepository<Memory>, ISoftDeleteRepository<Memory>
{
  Task<Dictionary<Guid, List<string>>> ListCoverPathsAsync(List<Guid> tripIds, CancellationToken cancellationToken);
  /// <summary>Tracked memory that belongs to a trip owned by <paramref name="ownerId"/>.</summary>
  Task<Memory?> GetOwnedAsync(Guid memoryId, Guid ownerId, CancellationToken cancellationToken = default);
  /// <summary>No tracking, ordered by (TakenAt, Id) for full trip journal aggregation.</summary>
  Task<IReadOnlyList<Memory>> ListByTripAsync(Guid tripId, CancellationToken cancellationToken = default);
  /// <summary>No tracking, keyset-paginated by ascending (TakenAt, Id).</summary>
  Task<CursorPage<Memory>> ListByTripPageAsync(Guid tripId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
  /// <summary>Checks whether the trip has a photo memory referencing <paramref name="mediaPath"/>.</summary>
  Task<bool> HasPhotoWithPathAsync(Guid tripId, string mediaPath, CancellationToken cancellationToken = default);
}
