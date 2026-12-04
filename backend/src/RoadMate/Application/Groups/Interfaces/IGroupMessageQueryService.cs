using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Shared;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupMessageQueryService
{
  Task<Result<List<GroupMessageDto>>> ListMessagesAsync(Guid userId, Guid groupId, DateTime? since, CancellationToken cancellationToken = default);
  Task<Result<CursorPageResponse<GroupMessageDto>>> ListMessagesPageAsync(Guid userId, Guid groupId, string? cursor, int? limit, CancellationToken cancellationToken = default);
}
