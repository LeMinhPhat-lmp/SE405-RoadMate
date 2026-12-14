using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Application.Maps.DTOs.Requests;

namespace RoadMate.Api.Controllers;

[EnableRateLimiting("maps-heavy")]
public class TripRouteController(ITripRouteService tripRouteService) : ApiControllerBase
{
  /// <remarks>
  /// ⚠ CẦN CẤU HÌNH Goong:ApiKey. Tính (hoặc tính lại) lộ trình của chuyến từ điểm đi/điểm dừng/điểm đến + tuỳ chọn tránh cao tốc/phí đã lưu,
  /// rồi LƯU plannedPolyline (dùng phát hiện lệch tuyến). Không có body = lập lộ trình đầy đủ (cập nhật cả distanceKm/etaMinutes, chỉ chuyến nháp/đang chạy).
  /// Có body.from = tính lại từ vị trí hiện tại cho chuyến đang chạy (chỉ cập nhật plannedPolyline).
  /// </remarks>
  [HttpPost("trips/{id:guid}/route")]
  public async Task<IActionResult> Refresh(
    [FromRoute(Name = "id")] Guid tripId,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshRouteRequest? request,
    CancellationToken cancellationToken) =>
    Handle(await tripRouteService.RefreshAsync(UserId, tripId, request ?? new RefreshRouteRequest(null, null, null), cancellationToken));
}
