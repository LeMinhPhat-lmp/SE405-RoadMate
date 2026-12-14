using RoadMate.Application.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Abstractions.Persistence;

public interface ITripRepository : IGenericRepository<Trip>, ISoftDeleteRepository<Trip>
{
  /// <summary>Tracked trip of this owner (no children loaded); null when missing or owned by someone else.</summary>
  Task<Trip?> GetOwnedAsync(Guid tripId, Guid ownerId, CancellationToken cancellationToken = default);
  /// <summary>Tracked, with waypoints, recipients, live position and stats.</summary>
  Task<Trip?> GetOwnedWithDetailsAsync(Guid tripId, Guid ownerId, CancellationToken cancellationToken = default);
  /// <summary>No tracking, with waypoints and recipients; newest first.</summary>
  Task<IReadOnlyList<Trip>> ListByOwnerAsync(Guid ownerId, TripStatus? tripStatus, CancellationToken cancellationToken = default);
  /// <summary>No tracking, keyset-paginated by descending (CreatedAt, Id).</summary>
  Task<CursorPage<Trip>> ListByOwnerPageAsync(Guid ownerId, TripStatus? tripStatus, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
  Task<bool> HasActiveAsync(Guid ownerId, CancellationToken cancellationToken = default);
  /// <summary>No tracking, active trip IDs only (lightweight monitor scan).</summary>
  Task<IReadOnlyList<Guid>> ListActiveIdsAsync(CancellationToken cancellationToken = default);
  /// <summary>Tracked single active trip with Live position (per-trip monitor check).</summary>
  Task<Trip?> GetActiveWithLiveAsync(Guid tripId, CancellationToken cancellationToken = default);
  /// <summary>Tracked active trips with Live and Waypoints (monitors).</summary>
  Task<IReadOnlyList<Trip>> ListActiveForMonitoringAsync(CancellationToken cancellationToken = default);
  /// <summary>Tracked trips of <paramref name="userId"/> attached to <paramref name="groupId"/>.</summary>
  Task<IReadOnlyList<Trip>> ListInGroupAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default);
  /// <summary>No tracking, with waypoints and stats for cloning and public detail views.</summary>
  Task<Trip?> GetByIdWithDetailsAsync(Guid tripId, CancellationToken cancellationToken = default);
  Task AdjustLikeCountAsync(Guid tripId, int delta, CancellationToken cancellationToken = default);
  Task AdjustBookmarkCountAsync(Guid tripId, int delta, CancellationToken cancellationToken = default);
  Task AdjustCommentCountAsync(Guid tripId, int delta, CancellationToken cancellationToken = default);
  Task IncrementCloneCountAsync(Guid tripId, CancellationToken cancellationToken = default);
}
