using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Application.Trips.Interfaces;

namespace RoadMate.Api.Controllers;

public class TripLifecycleController(ITripLifecycleService tripLifecycleService) : ApiControllerBase
{
  [HttpPost("trips/{id:guid}/start")]
  public async Task<IActionResult> Start(
    [FromRoute(Name = "id")] Guid tripId,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartTripRequest? request,
    CancellationToken cancellationToken) =>
    Handle(await tripLifecycleService.StartAsync(UserId, tripId, request ?? new StartTripRequest(null, null, null), cancellationToken));

  [HttpPost("trips/{id:guid}/finish")]
  public async Task<IActionResult> Finish([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await tripLifecycleService.FinishAsync(UserId, tripId, cancellationToken));

  [HttpGet("trips/{id:guid}/summary")]
  public async Task<IActionResult> Summary([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await tripLifecycleService.SummaryAsync(UserId, tripId, cancellationToken));

  /// <remarks>⚠ Server chỉ LƯU RestUntil. Việc tạm ngừng cảnh báo dừng lâu do app (client) thực hiện.</remarks>
  [HttpPost("trips/{id:guid}/rest")]
  public async Task<IActionResult> SetRest([FromRoute(Name = "id")] Guid tripId, RestRequest request, CancellationToken cancellationToken) => Handle(await tripLifecycleService.SetRestAsync(UserId, tripId, request.Minutes, cancellationToken));

  /// <summary>"Tôi vẫn ổn, đang đi tiếp": dời giờ dự kiến về (ngăn cảnh báo về trễ).</summary>
  [HttpPut("trips/{id:guid}/expected-return")]
  public async Task<IActionResult> ExtendReturn([FromRoute(Name = "id")] Guid tripId, ExtendReturnRequest request, CancellationToken cancellationToken) =>
    Handle(await tripLifecycleService.ExtendReturnAsync(UserId, tripId, request.ExpectedReturnTime, cancellationToken));

  [HttpDelete("trips/{id:guid}/rest")]
  public async Task<IActionResult> ClearRest([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await tripLifecycleService.ClearRestAsync(UserId, tripId, cancellationToken));
}
