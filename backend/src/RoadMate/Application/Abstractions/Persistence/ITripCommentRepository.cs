using RoadMate.Application.Common;
using RoadMate.Domain.Social;

namespace RoadMate.Application.Abstractions.Persistence;

public interface ITripCommentRepository : IGenericRepository<TripComment>, ISoftDeleteRepository<TripComment>
{
  Task<TripComment?> GetByIdAndTripAsync(Guid commentId, Guid tripId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default);
  Task<CursorPage<TripComment>> ListPageByTripAsync(Guid tripId, Guid? parentCommentId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
  Task<bool> SoftDeleteIfActiveAsync(Guid commentId, Guid tripId, Guid deletedBy, DateTimeOffset deletedAt, CancellationToken cancellationToken = default);
}
