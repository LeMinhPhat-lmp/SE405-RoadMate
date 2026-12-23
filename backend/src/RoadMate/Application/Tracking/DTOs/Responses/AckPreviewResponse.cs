namespace RoadMate.Application.Tracking.DTOs.Responses;

public record AckPreviewResponse(string OwnerName, string AlertType, double Lat, double Lng,
  DateTimeOffset RaisedAt, DateTimeOffset? LiveAt, DateTimeOffset? AckedAt);
