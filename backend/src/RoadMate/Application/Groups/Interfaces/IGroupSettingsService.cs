using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupSettingsService
{
  Task<Result<GroupResponse>> UpdateSettingsAsync(
    Guid userId,
    Guid groupId,
    UpdateGroupSettingsRequest request,
    CancellationToken cancellationToken);
}
