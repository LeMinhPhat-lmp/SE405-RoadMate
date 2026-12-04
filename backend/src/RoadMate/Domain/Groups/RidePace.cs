using RoadMate.Domain.Common;

namespace RoadMate.Domain.Groups;

public enum RidePace
{
  [WireValue("chill")] Chill,
  [WireValue("moderate")] Moderate,
  [WireValue("fast")] Fast
}
