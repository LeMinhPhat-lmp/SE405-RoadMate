using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Maps.Interfaces;

public interface IGeocodingService
{
  /// <summary>Toạ độ → địa chỉ gần nhất (Geocode V2, latlng). Có cache theo toạ độ làm tròn ~11 m.</summary>
  Task<Result<ReverseResult>> ReverseAsync(double latitude, double longitude, CancellationToken cancellationToken);
  /// <summary>Địa chỉ chữ → toạ độ (Geocode V2, address).</summary>
  Task<Result<List<GeocodeResult>>> ForwardAsync(string address, int? limit, CancellationToken cancellationToken);
  /// <summary>Toạ độ → tên đường đang đi (Geocode Street V2).</summary>
  Task<Result<StreetResult>> StreetAsync(double latitude, double longitude, CancellationToken cancellationToken);
}
