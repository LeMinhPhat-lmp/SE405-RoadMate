using RoadMate.Domain.Common;

namespace RoadMate.Domain.Trips;

public sealed partial class Trip
{
  /// <summary>Administrative moderation action: reverts a shared trip back to private visibility.</summary>
  public Result ForceUnpublish(DateTimeOffset currentTime)
  {
    if (Visibility == TripVisibility.Private) return Result.Success();
    Visibility = TripVisibility.Private;
    Touch(currentTime);
    return Result.Success();
  }
}
