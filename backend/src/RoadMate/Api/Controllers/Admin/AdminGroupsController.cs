using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminGroupsController(IAdminModerationService moderationService) : AdminControllerBase
{
  [HttpGet("groups")]
  public async Task<IActionResult> ListGroups(
    [FromQuery] int page = 1,
    [FromQuery] int perPage = 25,
    [FromQuery] string? sortBy = null,
    [FromQuery] string? sortOrder = "DESC",
    [FromQuery] string? search = null,
    [FromQuery] string? status = null,
    [FromQuery] string? visibility = null,
    [FromQuery] bool includeDeleted = false,
    CancellationToken cancellationToken = default) =>
    Handle(await moderationService.ListGroupsAsync(
      new AdminGroupFilter(new AdminPageQuery(page, perPage, sortBy, sortOrder), search, status, visibility, includeDeleted),
      cancellationToken));

  [HttpGet("groups/{id:guid}")]
  public async Task<IActionResult> GetGroup([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await moderationService.GetGroupAsync(id, cancellationToken));

  [HttpPost("groups/{id:guid}/close")]
  public async Task<IActionResult> CloseGroup([FromRoute] Guid id, [FromBody] AdminModerationReasonRequest? request, CancellationToken cancellationToken) =>
    Handle(await moderationService.CloseGroupAsync(UserId, id, request?.Reason, cancellationToken));

  [HttpDelete("groups/{id:guid}")]
  public async Task<IActionResult> DeleteGroup([FromRoute] Guid id, [FromQuery] string? reason = null, CancellationToken cancellationToken = default) =>
    Handle(await moderationService.DeleteGroupAsync(UserId, id, reason, cancellationToken));

  [HttpPost("groups/{id:guid}/restore")]
  public async Task<IActionResult> RestoreGroup([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await moderationService.RestoreGroupAsync(UserId, id, cancellationToken));
}
