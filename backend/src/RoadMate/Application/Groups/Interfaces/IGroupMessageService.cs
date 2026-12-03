using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Shared;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupMessageService
{
  Task<Result<GroupMessageResponse>> SendMessageAsync(Guid userId, Guid groupId, SendGroupMessageRequest request, CancellationToken cancellationToken);
  Task<Result<List<GroupMessageResponse>>> ListMessagesAsync(Guid userId, Guid groupId, DateTime? since, CancellationToken cancellationToken);
  Task<Result<CursorPageResponse<GroupMessageResponse>>> ListMessagesPageAsync(Guid userId, Guid groupId, string? cursor, int? limit, CancellationToken cancellationToken);
}
