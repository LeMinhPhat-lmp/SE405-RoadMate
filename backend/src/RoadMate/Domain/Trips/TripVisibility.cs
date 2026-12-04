using RoadMate.Domain.Common;

namespace RoadMate.Domain.Trips;

public enum TripVisibility
{
  [WireValue("private")] Private,
  [WireValue("followers")] Followers,
  [WireValue("public")] Public
}
