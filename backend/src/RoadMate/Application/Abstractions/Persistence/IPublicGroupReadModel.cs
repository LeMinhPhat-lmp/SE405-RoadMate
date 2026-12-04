using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IPublicGroupReadModel
{
  Task<CursorPage<PublicGroupSummaryDto>> BrowsePublicAsync(PublicGroupQuery query, CancellationToken cancellationToken = default);
  Task<PublicGroupDetailDto?> GetPublicDetailAsync(Guid groupId, Guid viewerUserId, CancellationToken cancellationToken = default);
}
