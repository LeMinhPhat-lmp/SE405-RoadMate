using RoadMate.Domain.Social;

namespace RoadMate.Application.Abstractions.Persistence;

public interface ITripLikeRepository : IGenericRepository<TripLike>
{
  Task<bool> InsertIgnoreDuplicateAsync(TripLike tripLike, CancellationToken cancellationToken = default);
  Task<bool> DeleteIfExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default);
  Task<bool> ExistsAsync(Guid tripId, Guid userId, CancellationToken cancellationToken = default);
}
