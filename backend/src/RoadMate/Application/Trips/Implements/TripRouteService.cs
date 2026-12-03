using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Maps;
using RoadMate.Application.Maps.DTOs.Requests;
using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Application.Maps.Interfaces;
using RoadMate.Application.Shared;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips.Implements;

public class TripRouteService(ITripRepository tripRepository, IRoutingService routingService, IUnitOfWork unitOfWork) : ITripRouteService
{
  public async Task<Result<TripRouteResponse>> RefreshAsync(Guid userId, Guid tripId, RefreshRouteRequest request, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (trip.Status == TripStatus.Finished) return Errors.TripFinished;
    var isReroute = request.From is not null;
    if (isReroute && trip.Status != TripStatus.Active) return Errors.TripNotActive;
    var orderedWaypoints = trip.Waypoints.OrderBy(waypoint => waypoint.Seq).ToList();
    var passedWaypointCount = request.PassedWaypoints ?? 0;
    if (passedWaypointCount < 0 || passedWaypointCount > orderedWaypoints.Count) return Error.Validation("INVALID_PASSED_WAYPOINTS", $"passedWaypoints phải từ 0 đến {orderedWaypoints.Count}.");
    var originPoint = isReroute ? request.From! : new LatLng(trip.OriginLat, trip.OriginLng);
    var remainingWaypoints = (isReroute ? orderedWaypoints.Skip(passedWaypointCount) : orderedWaypoints).Select(waypoint => new LatLng(waypoint.Lat, waypoint.Lng)).ToList();
    var directionsResult = await routingService.DirectionsAsync(
      new DirectionsRequest(originPoint, new LatLng(trip.DestLat, trip.DestLng), remainingWaypoints, trip.AvoidHighway, trip.AvoidToll, request.Vehicle), cancellationToken);
    if (directionsResult.IsFailure) return directionsResult.Error;
    trip.SetRoute(directionsResult.Value.Polyline, isReroute ? null : directionsResult.Value.DistanceKm, isReroute ? null : directionsResult.Value.EtaMinutes);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return new TripRouteResponse(trip.Id, isReroute, directionsResult.Value);
  }
}
