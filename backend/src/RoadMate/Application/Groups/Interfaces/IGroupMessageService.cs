using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupMessageService
{
  Task<Result<SendGroupMessageOutcome>> SendMessageAsync(Guid userId, Guid groupId, SendGroupMessageRequest request, CancellationToken cancellationToken = default);
  Task<Result> DeleteMessageAsync(Guid userId, Guid groupId, Guid messageId, CancellationToken cancellationToken = default);
}
