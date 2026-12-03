using RoadMate.Domain.Abstractions;

namespace RoadMate.Domain.Trips;

public sealed class TripWaypoint : Entity
{
  private TripWaypoint() { }
  public Guid TripId { get; private set; }
  public int Seq { get; private set; }
  public string Name { get; private set; } = "";
  public double Lat { get; private set; }
  public double Lng { get; private set; }
  public int? PlannedStayMin { get; private set; }

  internal static TripWaypoint Create(Guid tripId, int sequence, WaypointSpec waypointSpec) =>
    new() { Id = Guid.NewGuid(), TripId = tripId, Seq = sequence, Name = waypointSpec.Name, Lat = waypointSpec.Point.Lat, Lng = waypointSpec.Point.Lng, PlannedStayMin = waypointSpec.PlannedStayMin };
}
