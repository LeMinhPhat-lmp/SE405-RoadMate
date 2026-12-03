using RoadMate.Domain.Common;

namespace RoadMate.Domain.Trips;

/// <summary>
/// Pure statistics over GPS points sorted by time. Rules: a segment with dt ≤ 0 is skipped; a segment with dt &gt; 600 s (signal gap)
/// counts in NEITHER distance nor time (fix of the legacy inflated average speed); rest = speed &lt; 2 km/h; a stop = ≥ 120 s of rest.
/// </summary>
public static class TripStatistics
{
  public const double GapSeconds = 600, RestKmh = 2, StopSeconds = 120;

  public static TripStatisticsValues Compute(IReadOnlyList<TripPointSample> tripPoints, int alertCount)
  {
    double totalDistanceMeters = 0, movingDistanceMeters = 0, movingSeconds = 0, restSeconds = 0, currentStopSeconds = 0;
    var stopCount = 0; var hasCountedCurrentStop = false;

    for (var pointIndex = 1; pointIndex < tripPoints.Count; pointIndex++)
    {
      var previousPoint = tripPoints[pointIndex - 1]; var currentPoint = tripPoints[pointIndex];
      var segmentDistanceMeters = Geo.HaversineMeters(previousPoint.Lat, previousPoint.Lng, currentPoint.Lat, currentPoint.Lng);
      var elapsedSeconds = (currentPoint.RecordedAt - previousPoint.RecordedAt).TotalSeconds;
      if (elapsedSeconds <= 0 || elapsedSeconds > GapSeconds) continue;
      totalDistanceMeters += segmentDistanceMeters;
      var speedKilometersPerHour = currentPoint.Speed ?? segmentDistanceMeters / elapsedSeconds * 3.6;
      if (speedKilometersPerHour < RestKmh)
      {
        restSeconds += elapsedSeconds; currentStopSeconds += elapsedSeconds;
        if (!hasCountedCurrentStop && currentStopSeconds >= StopSeconds) { stopCount++; hasCountedCurrentStop = true; }
      }
      else { movingSeconds += elapsedSeconds; movingDistanceMeters += segmentDistanceMeters; currentStopSeconds = 0; hasCountedCurrentStop = false; }
    }

    return new TripStatisticsValues(
      Math.Round(totalDistanceMeters / 1000, 2), (int)(movingSeconds / 60), (int)(restSeconds / 60), stopCount,
      tripPoints.Select(point => point.Speed ?? 0).DefaultIfEmpty(0).Max(), movingSeconds > 0 ? Math.Round(movingDistanceMeters / movingSeconds * 3.6, 1) : 0,
      tripPoints.Select(point => point.Altitude ?? 0).DefaultIfEmpty(0).Max(), alertCount);
  }
}
