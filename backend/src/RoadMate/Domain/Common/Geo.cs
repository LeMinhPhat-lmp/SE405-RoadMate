namespace RoadMate.Domain.Common;

public static class Geo
{
  public static double HaversineMeters(double originLatitude, double originLongitude, double destinationLatitude, double destinationLongitude)
  {
    const double EarthRadiusMeters = 6371000;
    double latitudeDeltaRadians = double.DegreesToRadians(destinationLatitude - originLatitude);
    double longitudeDeltaRadians = double.DegreesToRadians(destinationLongitude - originLongitude);
    double haversineFactor = Math.Sin(latitudeDeltaRadians / 2) * Math.Sin(latitudeDeltaRadians / 2) +
      Math.Cos(double.DegreesToRadians(originLatitude)) * Math.Cos(double.DegreesToRadians(destinationLatitude)) * Math.Sin(longitudeDeltaRadians / 2) * Math.Sin(longitudeDeltaRadians / 2);
    return 2 * EarthRadiusMeters * Math.Asin(Math.Sqrt(Math.Clamp(haversineFactor, 0.0, 1.0)));
  }

  public static bool ValidLatLng(double latitude, double longitude) => latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;
}
