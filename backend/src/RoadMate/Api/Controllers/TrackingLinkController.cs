using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Tracking.Interfaces;

namespace RoadMate.Api.Controllers;

public class TrackingLinkController(ITrackingLinkService trackingLinkService) : ApiControllerBase
{
  /// <remarks>⚠ Link trỏ tới Tracking:BaseUrl (giá trị mẫu, chưa có web nhận link). Xem docs/SETUP_AND_LIMITATIONS.md.</remarks>
  [HttpPost("trips/{id:guid}/tracking-link")]
  public async Task<IActionResult> Create([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await trackingLinkService.CreateLinkAsync(UserId, tripId, cancellationToken));

  [HttpDelete("trips/{id:guid}/tracking-link")]
  public async Task<IActionResult> Disable([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await trackingLinkService.DisableLinkAsync(UserId, tripId, cancellationToken));
}
