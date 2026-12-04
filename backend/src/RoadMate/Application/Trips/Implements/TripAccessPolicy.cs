using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips.Implements;

public sealed class TripAccessPolicy(IFollowReadModel followReadModel) : ITripAccessPolicy
{
  public async Task<bool> CanViewAsync(Guid viewerUserId, Trip trip, CancellationToken cancellationToken = default)
  {
    if (trip.IsDeleted) return false;
    if (trip.OwnerId == viewerUserId) return true;
    if (trip.Status != TripStatus.Finished) return false;

    return trip.Visibility switch
    {
      TripVisibility.Public => true,
      TripVisibility.Followers => await followReadModel.IsFollowingAsync(viewerUserId, trip.OwnerId, cancellationToken),
      _ => false
    };
  }
}
