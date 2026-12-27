namespace RoadMate.Application.Social.DTOs.Requests;

public sealed class PublicTripFeedQueryRequest
{
  public string? Sort { get; set; }
  public string? Q { get; set; }
  public string? Tag { get; set; }
  public double? MinKm { get; set; }
  public double? MaxKm { get; set; }
  public double? NearLat { get; set; }
  public double? NearLng { get; set; }
  public Guid? OwnerId { get; set; }
  public string? Cursor { get; set; }
  public int? Limit { get; set; }
}
