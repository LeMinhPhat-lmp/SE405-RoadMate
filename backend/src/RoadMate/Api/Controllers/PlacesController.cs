using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using RoadMate.Api.Http;
using RoadMate.Application.Maps.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Api.Controllers;

/// <remarks>⚠ CẦN CẤU HÌNH Goong:ApiKey. Toàn bộ nhóm places/* và routes/* dùng chung key này.</remarks>
[EnableRateLimiting("maps")]
public class PlacesController(IPlaceService placeService, IGeocodingService geocodingService) : ApiControllerBase
{
  /// <param name="includeDistance">true: kèm distanceMeters từ (lat,lng) tới từng gợi ý.</param>
  [HttpGet("places/autocomplete")]
  public async Task<IActionResult> Autocomplete([FromQuery(Name = "q")] string searchQuery, [FromQuery(Name = "lat")] double? latitude, [FromQuery(Name = "lng")] double? longitude,
    [FromQuery] int? limit, [FromQuery(Name = "withDistance")] bool includeDistance, CancellationToken cancellationToken) =>
    Handle(await placeService.AutocompleteAsync(searchQuery, latitude, longitude, limit, includeDistance, cancellationToken));

  /// <remarks>
  /// ⚠ XẤP XỈ: Goong V2 (theo bộ doc hiện có) không có API tìm theo loại tiện ích, nên server dùng Autocomplete theo từ khoá
  /// rồi lọc theo bán kính thật bằng toạ độ của Place Detail (tốn tới 10 request chi tiết, đã có cache). type: gas_station|repair|hospital|clinic|pharmacy|atm|lodging|homestay|food|cafe.
  /// </remarks>
  [HttpGet("places/nearby")]
  [EnableRateLimiting("maps-heavy")]
  public async Task<IActionResult> Nearby([FromQuery(Name = "lat")] double? latitude, [FromQuery(Name = "lng")] double? longitude, [FromQuery(Name = "type")] string placeType,
    [FromQuery(Name = "radius")] int? radiusMeters, [FromQuery] int? limit, CancellationToken cancellationToken)
  {
    if (!latitude.HasValue || !longitude.HasValue)
    {
      return Errors.InvalidLocation.ToProblem(HttpContext);
    }
    return Handle(await placeService.NearbyAsync(latitude.Value, longitude.Value, placeType, radiusMeters ?? 5000, limit, cancellationToken));
  }

  [HttpGet("places/reverse")]
  public async Task<IActionResult> Reverse([FromQuery(Name = "lat")] double? latitude, [FromQuery(Name = "lng")] double? longitude, CancellationToken cancellationToken)
  {
    if (!latitude.HasValue || !longitude.HasValue)
    {
      return Errors.InvalidLocation.ToProblem(HttpContext);
    }
    return Handle(await geocodingService.ReverseAsync(latitude.Value, longitude.Value, cancellationToken));
  }

  /// <summary>Địa chỉ chữ → toạ độ.</summary>
  [HttpGet("places/geocode")]
  public async Task<IActionResult> Geocode([FromQuery] string address, [FromQuery] int? limit, CancellationToken cancellationToken) =>
    Handle(await geocodingService.ForwardAsync(address, limit, cancellationToken));

  /// <summary>Tên đường tại một toạ độ (hiển thị "Đang đi trên …" khi dẫn đường).</summary>
  [HttpGet("places/street")]
  public async Task<IActionResult> Street([FromQuery(Name = "lat")] double? latitude, [FromQuery(Name = "lng")] double? longitude, CancellationToken cancellationToken)
  {
    if (!latitude.HasValue || !longitude.HasValue)
    {
      return Errors.InvalidLocation.ToProblem(HttpContext);
    }
    return Handle(await geocodingService.StreetAsync(latitude.Value, longitude.Value, cancellationToken));
  }

  [HttpGet("places/{placeId}")]
  public async Task<IActionResult> Detail(string placeId, CancellationToken cancellationToken) => Handle(await placeService.DetailAsync(placeId, cancellationToken));

  /// <summary>Địa điểm con (cổng, sảnh, khu…) của địa điểm có hasChildren = true.</summary>
  [HttpGet("places/{placeId}/children")]
  public async Task<IActionResult> Children(string placeId, CancellationToken cancellationToken) => Handle(await placeService.ChildrenAsync(placeId, cancellationToken));
}
