using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Maps.Interfaces;

public interface IPlaceService
{
  /// <param name="includeDistance">true: gửi origin=location để Goong trả thêm distance_meters.</param>
  Task<Result<List<PlacePrediction>>> AutocompleteAsync(string searchQuery, double? latitude, double? longitude, int? limit, bool includeDistance, CancellationToken cancellationToken);
  Task<Result<PlaceDetail>> DetailAsync(string placeId, CancellationToken cancellationToken);
  /// <summary>Các địa điểm con (cổng, sảnh, khu…) của một địa điểm lớn (has_children = true).</summary>
  Task<Result<List<PlacePrediction>>> ChildrenAsync(string parentPlaceId, CancellationToken cancellationToken);
  /// <summary>Tìm tiện ích quanh vị trí (trạm xăng, sửa xe, bệnh viện…). Xấp xỉ bằng Autocomplete + Place Detail, xem docs/GOONG_INTEGRATION.md.</summary>
  Task<Result<List<NearbyPlace>>> NearbyAsync(double latitude, double longitude, string placeType, int radiusMeters, int? limit, CancellationToken cancellationToken);
}
