using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class TripSocialController(
  ITripVisibilityService tripVisibilityService,
  ITripFeedService tripFeedService,
  ITripInteractionService tripInteractionService,
  ITripCommentService tripCommentService,
  ITripCloneService tripCloneService) : ApiControllerBase
{
  [HttpPut("trips/{id:guid}/visibility")]
  public async Task<IActionResult> UpdateVisibility(
    [FromRoute(Name = "id")] Guid tripId,
    UpdateTripVisibilityRequest request,
    CancellationToken cancellationToken) =>
    Handle(await tripVisibilityService.UpdateVisibilityAsync(UserId, tripId, request, cancellationToken));

  [HttpGet("public/trips/{id:guid}")]
  public async Task<IActionResult> GetPublicDetail(
    [FromRoute(Name = "id")] Guid tripId,
    CancellationToken cancellationToken) =>
    Handle(await tripFeedService.GetPublicDetailAsync(UserId, tripId, cancellationToken));

  [HttpGet("public/trips/{id:guid}/memories")]
  public async Task<IActionResult> ListMemories(
    [FromRoute(Name = "id")] Guid tripId,
    [FromQuery] string? cursor,
    [FromQuery] int? limit,
    CancellationToken cancellationToken) =>
    Handle(await tripFeedService.ListMemoriesAsync(UserId, tripId, cursor, limit, cancellationToken));

  [HttpPost("public/trips/{id:guid}/like")]
  [EnableRateLimiting("social")]
  public async Task<IActionResult> Like(
    [FromRoute(Name = "id")] Guid tripId,
    CancellationToken cancellationToken) =>
    Handle(await tripInteractionService.LikeAsync(UserId, tripId, cancellationToken));

  [HttpDelete("public/trips/{id:guid}/like")]
  public async Task<IActionResult> Unlike(
    [FromRoute(Name = "id")] Guid tripId,
    CancellationToken cancellationToken) =>
    Handle(await tripInteractionService.UnlikeAsync(UserId, tripId, cancellationToken));

  [HttpPost("public/trips/{id:guid}/bookmark")]
  [EnableRateLimiting("social")]
  public async Task<IActionResult> Bookmark(
    [FromRoute(Name = "id")] Guid tripId,
    CancellationToken cancellationToken) =>
    Handle(await tripInteractionService.BookmarkAsync(UserId, tripId, cancellationToken));

  [HttpDelete("public/trips/{id:guid}/bookmark")]
  public async Task<IActionResult> Unbookmark(
    [FromRoute(Name = "id")] Guid tripId,
    CancellationToken cancellationToken) =>
    Handle(await tripInteractionService.UnbookmarkAsync(UserId, tripId, cancellationToken));

  [HttpGet("public/trips/{id:guid}/comments")]
  public async Task<IActionResult> ListComments(
    [FromRoute(Name = "id")] Guid tripId,
    [FromQuery] Guid? parentId,
    [FromQuery] string? cursor,
    [FromQuery] int? limit,
    CancellationToken cancellationToken) =>
    Handle(await tripCommentService.ListCommentsAsync(UserId, tripId, parentId, cursor, limit, cancellationToken));

  [HttpPost("public/trips/{id:guid}/comments")]
  [EnableRateLimiting("social")]
  public async Task<IActionResult> AddComment(
    [FromRoute(Name = "id")] Guid tripId,
    CreateTripCommentRequest request,
    CancellationToken cancellationToken) =>
    HandleCreated(await tripCommentService.AddCommentAsync(UserId, tripId, request, cancellationToken));

  [HttpDelete("public/trips/{id:guid}/comments/{commentId:guid}")]
  public async Task<IActionResult> DeleteComment(
    [FromRoute(Name = "id")] Guid tripId,
    Guid commentId,
    CancellationToken cancellationToken) =>
    Handle(await tripCommentService.DeleteCommentAsync(UserId, tripId, commentId, cancellationToken));

  [HttpPost("public/trips/{id:guid}/clone")]
  [EnableRateLimiting("social")]
  public async Task<IActionResult> Clone(
    [FromRoute(Name = "id")] Guid tripId,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CloneTripRequest? request,
    CancellationToken cancellationToken) =>
    HandleCreated(await tripCloneService.CloneAsync(UserId, tripId, request, cancellationToken));
}
