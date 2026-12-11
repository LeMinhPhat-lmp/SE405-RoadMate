using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Alerts.DTOs.Requests;

namespace RoadMate.Api.Controllers;

public class AlertsController(IAlertService alertService, IAlertLifecycleService alertLifecycleService) : ApiControllerBase
{
  /// <remarks> 
  /// ⚠ CẦN CẤU HÌNH để chạy đúng mục đích: Sms:Provider=esms (+ ApiKey/SecretKey/Brandname) để gửi SMS thật; Firebase:CredentialPath cho push.
  /// Nếu chưa cấu hình, cảnh báo vẫn được tạo nhưng "gửi" chỉ là ghi log.
  /// </remarks>
  [HttpPost("trips/{tripId:guid}/alerts")]
  [EnableRateLimiting("alerts")]
  public async Task<IActionResult> Create(Guid tripId, CreateAlertRequest request, CancellationToken cancellationToken) => HandleCreated(await alertService.CreateAsync(UserId, tripId, request, cancellationToken));

  [HttpGet("trips/{tripId:guid}/alerts")]
  public async Task<IActionResult> List(Guid tripId, CancellationToken cancellationToken) => Handle(await alertService.ListAsync(UserId, tripId, cancellationToken));

  [HttpGet("trips/{tripId:guid}/alerts/paged")]
  public async Task<IActionResult> ListPaged(Guid tripId, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken) =>
    Handle(await alertService.ListPageAsync(UserId, tripId, cursor, limit, cancellationToken));

  [HttpPost("alerts/{id:guid}/locations")]
  public async Task<IActionResult> Location([FromRoute(Name = "id")] Guid alertId, AlertLocationRequest request, CancellationToken cancellationToken) => Handle(await alertLifecycleService.UpdateLocationAsync(UserId, alertId, request, cancellationToken));

  /// <summary>"Tôi ổn" - báo nhầm.</summary>
  [HttpPost("alerts/{id:guid}/cancel")]
  public async Task<IActionResult> Cancel([FromRoute(Name = "id")] Guid alertId, CancellationToken cancellationToken) => Handle(await alertLifecycleService.CancelAsync(UserId, alertId, cancellationToken));

  [HttpPost("alerts/{id:guid}/resolve")]
  public async Task<IActionResult> Resolve([FromRoute(Name = "id")] Guid alertId, CancellationToken cancellationToken) => Handle(await alertLifecycleService.ResolveAsync(UserId, alertId, cancellationToken));
}
