using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class FeedController(ITripFeedService tripFeedService) : ApiControllerBase
{
  [HttpGet("feed/trips")]
  public async Task<IActionResult> ExploreTrips(
    [FromQuery] PublicTripFeedQueryRequest queryRequest,
    CancellationToken cancellationToken) =>
    Handle(await tripFeedService.ExploreAsync(UserId, queryRequest, cancellationToken));

  [HttpGet("me/bookmarks")]
  public async Task<IActionResult> ListMyBookmarks(
    [FromQuery] string? cursor,
    [FromQuery] int? limit,
    CancellationToken cancellationToken) =>
    Handle(await tripFeedService.ListBookmarksAsync(UserId, cursor, limit, cancellationToken));
}
