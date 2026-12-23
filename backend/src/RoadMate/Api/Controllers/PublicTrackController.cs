using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Tracking.Interfaces;
using RoadMate.Application.Alerts.Interfaces;

namespace RoadMate.Api.Controllers;

[AllowAnonymous]
[EnableRateLimiting("public")]
public class PublicTrackController(IPublicTrackingService publicTrackingService, IAlertAckService alertAckService) : ApiControllerBase
{
  [HttpGet("public/track/{token}")]
  public async Task<IActionResult> Get([FromRoute(Name = "token")] string trackingToken, CancellationToken cancellationToken) => Handle(await publicTrackingService.GetAsync(trackingToken, cancellationToken));

  [HttpGet("public/track/{token}/route")]
  public async Task<IActionResult> Route([FromRoute(Name = "token")] string trackingToken, CancellationToken cancellationToken) => Handle(await publicTrackingService.GetRouteAsync(trackingToken, cancellationToken));

  // Link previews are read-only. Only an explicit POST acknowledges contact.
  [HttpGet("public/ack/{token}")]
  [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
  public async Task<IActionResult> PreviewAck(string token, CancellationToken cancellationToken) =>
    Handle(await alertAckService.PreviewAsync(token, cancellationToken));

  /// <summary>
  /// Người thân bấm link xác nhận trong SMS ("đã liên lạc được"). Token riêng của từng liên hệ: chỉ dừng SMS lặp cho người đó,
  /// cảnh báo vẫn mở cho tới khi chủ chuyến bấm "Tôi ổn". Thay thế endpoint cũ public/track/{token}/ack (đã bỏ vì không an toàn).
  /// </summary>
  [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
  [HttpPost("public/ack/{token}")]
  public async Task<IActionResult> Ack([FromRoute(Name = "token")] string acknowledgmentToken, CancellationToken cancellationToken) => Handle(await alertAckService.AckAsync(acknowledgmentToken, cancellationToken));
}
