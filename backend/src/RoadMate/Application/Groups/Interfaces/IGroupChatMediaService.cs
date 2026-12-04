using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupChatMediaService
{
  Task<Result<ChatMediaUploadUrlResponse>> CreateUploadUrlAsync(
    Guid userId,
    Guid groupId,
    ChatMediaUploadUrlRequest request,
    CancellationToken cancellationToken = default);
}
