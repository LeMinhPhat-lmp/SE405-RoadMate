using RoadMate.Domain.Common;

namespace RoadMate.Domain.ValueObjects;

/// <summary>Validated WGS84 coordinate (finite, lat ∈ [−90,90], lng ∈ [−180,180]).</summary>
public readonly record struct GeoPoint
{
  private GeoPoint(double latitude, double longitude) { Lat = latitude; Lng = longitude; }
  public double Lat { get; }
  public double Lng { get; }

  public static Result<GeoPoint> Create(double latitude, double longitude) =>
    double.IsFinite(latitude) && double.IsFinite(longitude) && Geo.ValidLatLng(latitude, longitude) ? new GeoPoint(latitude, longitude) : Errors.InvalidLocation;

  /// <summary>For values already validated/persisted (entities rebuilding a point from stored columns).</summary>
  internal static GeoPoint FromTrusted(double latitude, double longitude) => new(latitude, longitude);

  public double DistanceMetersTo(GeoPoint otherPoint) => Geo.HaversineMeters(Lat, Lng, otherPoint.Lat, otherPoint.Lng);
}
