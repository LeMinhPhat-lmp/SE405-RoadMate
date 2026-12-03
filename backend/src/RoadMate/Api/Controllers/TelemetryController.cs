using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Application.Tracking.Interfaces;

namespace RoadMate.Api.Controllers;

public class TelemetryController(ITelemetryService telemetryService) : ApiControllerBase
{
  [HttpPost("trips/{id:guid}/points")]
  public async Task<IActionResult> AddPoints([FromRoute(Name = "id")] Guid tripId, AddPointsRequest request, CancellationToken cancellationToken) => Handle(await telemetryService.AddPointsAsync(UserId, tripId, request, cancellationToken));

  /// <remarks>
  /// Lưu vị trí/pin/mạng; server dùng để phát hiện mất tín hiệu và về trễ. Nếu chuyến đã gắn nhóm, response chứa vị trí các
  /// thành viên và tin nhắn mới (gửi <c>messagesSince</c> để nhận). Pin yếu/lệch tuyến/dừng lâu do app tự gửi POST alerts.
  /// </remarks>
  [HttpPost("trips/{id:guid}/heartbeat")]
  public async Task<IActionResult> Heartbeat([FromRoute(Name = "id")] Guid tripId, HeartbeatRequest request, CancellationToken cancellationToken) => Handle(await telemetryService.HeartbeatAsync(UserId, tripId, request, cancellationToken));
}
