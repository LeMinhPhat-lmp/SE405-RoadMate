namespace RoadMate.Application.Groups.DTOs.Requests;

public sealed class PublicGroupFilterRequest
{
  public string? Q { get; set; }
  public string? Pace { get; set; }
  public int? MinBikeCc { get; set; }
  public int? MaxBikeCc { get; set; }
  public DateTime? DepartFrom { get; set; }
  public DateTime? DepartTo { get; set; }
  public double? NearLat { get; set; }
  public double? NearLng { get; set; }
  public double? RadiusKm { get; set; }
  public string? Tag { get; set; }
  public bool HasSlotsOnly { get; set; } = true;
  public string? Cursor { get; set; }
  public int? Limit { get; set; }
}
