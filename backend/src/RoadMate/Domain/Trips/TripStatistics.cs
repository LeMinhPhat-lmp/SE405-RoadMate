using RoadMate.Domain.Common;

namespace RoadMate.Domain.Trips;

/// <summary>
/// Pure statistics over GPS points sorted by time. Rules: a segment with dt ≤ 0 is skipped; a segment with dt &gt; 600 s (signal gap)
/// counts in NEITHER distance nor time (and resets continuous stop tracking); rest = speed &lt; 2 km/h; a stop = ≥ 120 s of rest.
/// </summary>
public static class TripStatistics
{
  public const double GapSeconds = 600, RestKmh = 2, StopSeconds = 120;

  public static TripStatisticsValues Compute(IReadOnlyList<TripPointSample> tripPoints, int alertCount)
  {
    var accumulator = new TripStatisticsAccumulator();
    for (var pointIndex = 0; pointIndex < tripPoints.Count; pointIndex++)
    {
      accumulator.Add(tripPoints[pointIndex]);
    }
    return accumulator.Build(alertCount);
  }
}

/// <summary>Streaming accumulator so large trips can compute statistics without loading all points into memory at once.</summary>
public sealed class TripStatisticsAccumulator
{
  private TripPointSample? _previousPoint;
  private double _totalDistanceMeters;
  private double _movingDistanceMeters;
  private double _movingSeconds;
  private double _restSeconds;
  private double _currentStopSeconds;
  private double _maxSpeed;
  private double _maxAltitude;
  private int _stopCount;
  private bool _hasCountedCurrentStop;

  public void Add(TripPointSample currentPoint)
  {
    if (currentPoint.Speed is { } pointSpeed && double.IsFinite(pointSpeed) && pointSpeed > _maxSpeed)
    {
      _maxSpeed = pointSpeed;
    }
    if (currentPoint.Altitude is { } pointAltitude && double.IsFinite(pointAltitude) && pointAltitude > _maxAltitude)
    {
      _maxAltitude = pointAltitude;
    }

    if (_previousPoint is not { } previousPoint)
    {
      _previousPoint = currentPoint;
      return;
    }

    var elapsedSeconds = (currentPoint.RecordedAt - previousPoint.RecordedAt).TotalSeconds;
    if (elapsedSeconds <= 0)
    {
      _previousPoint = currentPoint;
      return;
    }

    if (elapsedSeconds > TripStatistics.GapSeconds)
    {
      _currentStopSeconds = 0;
      _hasCountedCurrentStop = false;
      _previousPoint = currentPoint;
      return;
    }

    var segmentDistanceMeters = Geo.HaversineMeters(previousPoint.Lat, previousPoint.Lng, currentPoint.Lat, currentPoint.Lng);
    _totalDistanceMeters += segmentDistanceMeters;
    var speedKilometersPerHour = currentPoint.Speed ?? segmentDistanceMeters / elapsedSeconds * 3.6;
    if (double.IsFinite(speedKilometersPerHour) && speedKilometersPerHour > _maxSpeed)
    {
      _maxSpeed = speedKilometersPerHour;
    }

    if (speedKilometersPerHour < TripStatistics.RestKmh)
    {
      _restSeconds += elapsedSeconds;
      _currentStopSeconds += elapsedSeconds;
      if (!_hasCountedCurrentStop && _currentStopSeconds >= TripStatistics.StopSeconds)
      {
        _stopCount++;
        _hasCountedCurrentStop = true;
      }
    }
    else
    {
      _movingSeconds += elapsedSeconds;
      _movingDistanceMeters += segmentDistanceMeters;
      _currentStopSeconds = 0;
      _hasCountedCurrentStop = false;
    }

    _previousPoint = currentPoint;
  }

  public TripStatisticsValues Build(int alertCount) => new(
    Math.Round(_totalDistanceMeters / 1000, 2),
    (int)(_movingSeconds / 60),
    (int)(_restSeconds / 60),
    _stopCount,
    Math.Round(_maxSpeed, 1),
    _movingSeconds > 0 ? Math.Round(_movingDistanceMeters / _movingSeconds * 3.6, 1) : 0,
    _maxAltitude,
    alertCount);
}
