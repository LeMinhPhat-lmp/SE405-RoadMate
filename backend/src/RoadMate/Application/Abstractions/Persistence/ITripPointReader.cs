using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Abstractions.Persistence;

public interface ITripPointReader
{
  Task<IReadOnlyList<TripPointSample>> ListAsync(Guid tripId, CancellationToken cancellationToken = default);
  IAsyncEnumerable<TripPointSample> StreamAsync(Guid tripId, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<TripPointSample>> LastAsync(Guid tripId, int count, CancellationToken cancellationToken = default);
}
