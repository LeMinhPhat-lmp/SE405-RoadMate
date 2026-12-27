using RoadMate.Application.Common;
using RoadMate.Application.Shared;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Trips.Mappers;

public static class TripMappers
{
  public static WaypointResponse ToDto(this TripWaypoint waypoint) => new(waypoint.Seq, waypoint.Name, waypoint.Lat, waypoint.Lng, waypoint.PlannedStayMin);
  public static TripStatsResponse ToDto(this TripStats tripStats) => new(tripStats.DistanceKm, tripStats.MovingMin, tripStats.RestMin, tripStats.StopCount, tripStats.MaxSpeed, tripStats.AvgSpeed, tripStats.MaxAltitude, tripStats.AlertCount);

  public static TripResponse ToDto(this Trip trip, string trackingBaseUrl) => new(trip.Id, trip.Title, EnumWire.ToWire(trip.Status),
    new LocationResponse(trip.OriginName, trip.OriginLat, trip.OriginLng), new LocationResponse(trip.DestName, trip.DestLat, trip.DestLng),
    trip.Waypoints.OrderBy(waypoint => waypoint.Seq).Select(waypoint => waypoint.ToDto()).ToList(), trip.PlannedPolyline, trip.DistanceKm, trip.EtaMinutes,
    trip.AvoidHighway, trip.AvoidToll, trip.StartTime.ToWire(), trip.EndTime.ToWire(), trip.ExpectedReturnTime.ToWire(), trip.IdleMinutes,
    trip.CrashSensitivity is { } crashSensitivity ? EnumWire.ToWire(crashSensitivity) : null, trip.LiveShare,
    TrackingUrl.Build(trackingBaseUrl, trip.TrackingToken), trip.RestUntil.ToWire(), trip.Recipients.Select(recipient => recipient.ContactId).ToList(), trip.GroupId,
    EnumWire.ToWire(trip.Visibility), trip.ShareCaption, trip.CoverMediaPath, TripTags.Parse(trip.TagsCsv));

  public static TripListItemResponse ToListItem(this Trip trip) =>
    new(trip.Id, trip.Title, EnumWire.ToWire(trip.Status), trip.OriginName, trip.DestName, trip.DistanceKm, trip.StartTime.ToWire(), trip.EndTime.ToWire(), trip.CreatedAt);

  /// <summary>Request → domain input. The request was validated (coordinates, sensitivity), so parsing cannot fail here.</summary>
  public static TripDetails ToDetails(this TripUpsertRequest request) => new(
    request.Title, request.Origin.Name, GeoPoint.Create(request.Origin.Lat, request.Origin.Lng).Value, request.Destination.Name, GeoPoint.Create(request.Destination.Lat, request.Destination.Lng).Value,
    request.PlannedPolyline, request.DistanceKm ?? 0, request.EtaMinutes ?? 0, request.AvoidHighway, request.AvoidToll, request.ExpectedReturnTime.ToUtcOffset(), request.IdleMinutes,
    EnumWire.TryParse<RoadMate.Domain.Users.CrashSensitivity>(request.CrashSensitivity, out var crashSensitivity) ? crashSensitivity : null, request.LiveShare);

  public static List<WaypointSpec> ToSpecs(this TripUpsertRequest request) =>
    (request.Waypoints ?? []).Select(waypoint => new WaypointSpec(waypoint.Name, GeoPoint.Create(waypoint.Lat, waypoint.Lng).Value, waypoint.PlannedStayMin)).ToList();
}
