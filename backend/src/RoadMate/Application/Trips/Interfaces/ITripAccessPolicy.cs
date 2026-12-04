using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips.Interfaces;

public interface ITripAccessPolicy
{
  Task<bool> CanViewAsync(Guid viewerUserId, Trip trip, CancellationToken cancellationToken = default);
}
