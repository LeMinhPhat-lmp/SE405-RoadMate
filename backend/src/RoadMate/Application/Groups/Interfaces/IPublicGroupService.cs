using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IPublicGroupService
{
  Task<Result<CursorPage<PublicGroupSummaryDto>>> BrowsePublicAsync(Guid viewerUserId, PublicGroupFilterRequest filterRequest, CancellationToken cancellationToken);
  Task<Result<PublicGroupDetailDto>> GetPublicDetailAsync(Guid viewerUserId, Guid groupId, CancellationToken cancellationToken);
  Task<Result<GroupResponse>> UpdateSettingsAsync(Guid userId, Guid groupId, UpdateGroupSettingsRequest request, CancellationToken cancellationToken);
}
