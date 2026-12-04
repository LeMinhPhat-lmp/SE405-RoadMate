using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class PublicGroupsController(IPublicGroupService publicGroupService) : ApiControllerBase
{
  [HttpGet("groups/public")]
  public async Task<IActionResult> Browse([FromQuery] PublicGroupFilterRequest filterRequest, CancellationToken cancellationToken) =>
    Handle(await publicGroupService.BrowsePublicAsync(UserId, filterRequest, cancellationToken));

  [HttpGet("groups/{id:guid}/public")]
  public async Task<IActionResult> GetDetail([FromRoute(Name = "id")] Guid groupId, CancellationToken cancellationToken) =>
    Handle(await publicGroupService.GetPublicDetailAsync(UserId, groupId, cancellationToken));

  [HttpPatch("groups/{id:guid}/settings")]
  public async Task<IActionResult> UpdateSettings([FromRoute(Name = "id")] Guid groupId, UpdateGroupSettingsRequest request, CancellationToken cancellationToken) =>
    Handle(await publicGroupService.UpdateSettingsAsync(UserId, groupId, request, cancellationToken));
}
