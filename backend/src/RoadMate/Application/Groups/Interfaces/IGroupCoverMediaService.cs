using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupCoverMediaService
{
  Task<Result<GroupCoverUploadUrlResponse>> CreateUploadUrlAsync(
    Guid userId,
    Guid groupId,
    GroupCoverUploadUrlRequest request,
    CancellationToken cancellationToken = default);
}
