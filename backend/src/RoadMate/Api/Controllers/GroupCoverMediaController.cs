using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Interfaces;

namespace RoadMate.Api.Controllers;

/// <remarks>Cấp URL PUT đã ký cho trưởng đoàn upload ảnh bìa nhóm trực tiếp lên Storage.</remarks>
public sealed class GroupCoverMediaController(IGroupCoverMediaService groupCoverMediaService) : ApiControllerBase
{
  [HttpPost("groups/{id:guid}/cover/upload-url")]
  [EnableRateLimiting("upload")]
  public async Task<IActionResult> CreateUploadUrl(
    [FromRoute(Name = "id")] Guid groupId,
    GroupCoverUploadUrlRequest request,
    CancellationToken cancellationToken) =>
    Handle(await groupCoverMediaService.CreateUploadUrlAsync(UserId, groupId, request, cancellationToken));
}
