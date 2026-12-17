using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminCommentsController(IAdminModerationService moderationService) : AdminControllerBase
{
  [HttpGet("comments")]
  public async Task<IActionResult> ListComments(
    [FromQuery] int page = 1,
    [FromQuery] int perPage = 25,
    [FromQuery] string? sortBy = null,
    [FromQuery] string? sortOrder = "DESC",
    [FromQuery] string? search = null,
    [FromQuery] Guid? tripId = null,
    [FromQuery] Guid? authorId = null,
    [FromQuery] bool includeDeleted = false,
    CancellationToken cancellationToken = default) =>
    Handle(await moderationService.ListCommentsAsync(
      new AdminCommentFilter(new AdminPageQuery(page, perPage, sortBy, sortOrder), search, tripId, authorId, includeDeleted),
      cancellationToken));

  [HttpDelete("comments/{id:guid}")]
  public async Task<IActionResult> DeleteComment([FromRoute] Guid id, [FromQuery] string? reason = null, CancellationToken cancellationToken = default) =>
    Handle(await moderationService.DeleteCommentAsync(UserId, id, reason, cancellationToken));
}
