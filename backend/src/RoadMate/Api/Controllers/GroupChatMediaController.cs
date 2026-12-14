using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Interfaces;

namespace RoadMate.Api.Controllers;

/// <remarks>Cấp URL PUT đã ký để upload ảnh chat nhóm (tối đa 10 MB) trực tiếp lên Storage.</remarks>
public sealed class GroupChatMediaController(IGroupChatMediaService groupChatMediaService) : ApiControllerBase
{
  [HttpPost("groups/{id:guid}/chat/upload-url")]
  [EnableRateLimiting("upload")]
  public async Task<IActionResult> CreateUploadUrl(
    [FromRoute(Name = "id")] Guid groupId,
    ChatMediaUploadUrlRequest request,
    CancellationToken cancellationToken) =>
    Handle(await groupChatMediaService.CreateUploadUrlAsync(UserId, groupId, request, cancellationToken));
}
