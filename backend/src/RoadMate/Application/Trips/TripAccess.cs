using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips;

public static class TripAccess
{
  /// <summary>Owner's trip that must be Active (GPS, heartbeat, alerts, rest, finish). 404 TRIP_NOT_FOUND / 409 TRIP_NOT_ACTIVE.</summary>
  public static async Task<Result<Trip>> GetOwnedActiveAsync(this ITripRepository tripRepository, Guid tripId, Guid userId, bool includeDetails, CancellationToken cancellationToken)
  {
    var trip = includeDetails ? await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken) : await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    return trip.Status == TripStatus.Active ? trip : Errors.TripNotActive;
  }

  /// <summary>Every id must be one of the user's (non-deleted) contacts; returns the de-duplicated list.</summary>
  public static async Task<Result<List<Guid>>> ResolveOwnedContactIdsAsync(this IEmergencyContactRepository emergencyContactRepository, Guid userId, IEnumerable<Guid>? contactIds, CancellationToken cancellationToken)
  {
    var distinctContactIds = (contactIds ?? []).Distinct().ToList();
    if (distinctContactIds.Count == 0) return distinctContactIds;
    var ownedContactIds = await emergencyContactRepository.FilterOwnedIdsAsync(userId, distinctContactIds, cancellationToken);
    return ownedContactIds.Count == distinctContactIds.Count ? distinctContactIds : Error.Validation("INVALID_CONTACT", "Có liên hệ không thuộc về bạn.");
  }
}
