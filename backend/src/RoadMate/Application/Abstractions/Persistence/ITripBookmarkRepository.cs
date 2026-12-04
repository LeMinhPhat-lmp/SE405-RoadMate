using RoadMate.Domain.Social;

namespace RoadMate.Application.Abstractions.Persistence;

public interface ITripBookmarkRepository : IGenericRepository<TripBookmark>
{
  Task<bool> InsertIgnoreDuplicateAsync(TripBookmark tripBookmark, CancellationToken cancellationToken = default);
  Task<bool> DeleteIfExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default);
  Task<bool> ExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default);
}
