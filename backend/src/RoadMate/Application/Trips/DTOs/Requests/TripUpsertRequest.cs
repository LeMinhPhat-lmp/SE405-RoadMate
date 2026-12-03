using RoadMate.Application.Shared;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips.DTOs.Requests;

public record TripUpsertRequest(string Title, LocationResponse Origin, LocationResponse Destination, List<WaypointRequest>? Waypoints,
  string? PlannedPolyline, double? DistanceKm, int? EtaMinutes, bool AvoidHighway, bool AvoidToll, DateTime? ExpectedReturnTime,
  int? IdleMinutes, string? CrashSensitivity, bool LiveShare, List<Guid>? AlertContactIds)
{
  internal IReadOnlyList<WaypointSpec> ToSpecs() =>
    (Waypoints ?? []).Select(waypoint => new WaypointSpec(waypoint.Name, RoadMate.Domain.ValueObjects.GeoPoint.Create(waypoint.Lat, waypoint.Lng).Value, waypoint.PlannedStayMin)).ToList();
}
