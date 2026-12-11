using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class GroupJoinRequestsController(IGroupJoinRequestService groupJoinRequestService) : ApiControllerBase
{
  [HttpPost("groups/{id:guid}/join-requests")]
  [EnableRateLimiting("group-join")]
  public async Task<IActionResult> Submit(
    [FromRoute(Name = "id")] Guid groupId,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateJoinRequestRequest? request,
    CancellationToken cancellationToken) =>
    HandleCreated(await groupJoinRequestService.SubmitAsync(UserId, groupId, request ?? new CreateJoinRequestRequest(), cancellationToken));

  [HttpGet("groups/join-requests/mine")]
  public async Task<IActionResult> ListMine(CancellationToken cancellationToken) =>
    Handle(await groupJoinRequestService.ListMineAsync(UserId, cancellationToken));

  [HttpDelete("groups/{id:guid}/join-requests/{requestId:guid}")]
  public async Task<IActionResult> Cancel(
    [FromRoute(Name = "id")] Guid groupId,
    Guid requestId,
    CancellationToken cancellationToken) =>
    Handle(await groupJoinRequestService.CancelAsync(UserId, groupId, requestId, cancellationToken));

  [HttpGet("groups/{id:guid}/join-requests")]
  public async Task<IActionResult> ListForGroup(
    [FromRoute(Name = "id")] Guid groupId,
    [FromQuery] string? status,
    CancellationToken cancellationToken) =>
    Handle(await groupJoinRequestService.ListForGroupAsync(UserId, groupId, status, cancellationToken));

  [HttpPost("groups/{id:guid}/join-requests/{requestId:guid}/approve")]
  public async Task<IActionResult> Approve(
    [FromRoute(Name = "id")] Guid groupId,
    Guid requestId,
    CancellationToken cancellationToken) =>
    Handle(await groupJoinRequestService.ApproveAsync(UserId, groupId, requestId, cancellationToken));

  [HttpPost("groups/{id:guid}/join-requests/{requestId:guid}/reject")]
  public async Task<IActionResult> Reject(
    [FromRoute(Name = "id")] Guid groupId,
    Guid requestId,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RejectJoinRequestRequest? request,
    CancellationToken cancellationToken) =>
    Handle(await groupJoinRequestService.RejectAsync(UserId, groupId, requestId, request, cancellationToken));
}
