using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupAccessService
{
  Task<Result> EnsureMemberAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default);
  Task<Result<string>> GetMemberDisplayNameAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default);
}
