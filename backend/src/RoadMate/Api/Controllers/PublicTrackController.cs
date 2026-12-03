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
  /// <remarks>⚠ Chỉ là API: chưa có trang web người thân và domain (Tracking:BaseUrl) mới là giá trị mẫu.</remarks>
  [HttpGet("public/track/{token}")]
  public async Task<IActionResult> Get([FromRoute(Name = "token")] string trackingToken, CancellationToken cancellationToken) => Handle(await publicTrackingService.GetAsync(trackingToken, cancellationToken));

  [HttpGet("public/track/{token}/route")]
  public async Task<IActionResult> Route([FromRoute(Name = "token")] string trackingToken, CancellationToken cancellationToken) => Handle(await publicTrackingService.GetRouteAsync(trackingToken, cancellationToken));

  /// <summary>
  /// Người thân bấm link xác nhận trong SMS ("đã liên lạc được"). Token riêng của từng liên hệ: chỉ dừng SMS lặp cho người đó,
  /// cảnh báo vẫn mở cho tới khi chủ chuyến bấm "Tôi ổn". Thay thế endpoint cũ public/track/{token}/ack (đã bỏ vì không an toàn).
  /// </summary>
  [HttpPost("public/ack/{token}")]
  public async Task<IActionResult> Ack([FromRoute(Name = "token")] string acknowledgmentToken, CancellationToken cancellationToken) => Handle(await alertAckService.AckAsync(acknowledgmentToken, cancellationToken));
}
