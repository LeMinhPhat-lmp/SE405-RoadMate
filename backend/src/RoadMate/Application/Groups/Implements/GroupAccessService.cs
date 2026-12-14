using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupAccessService(IGroupRepository groupRepository) : IGroupAccessService
{
  public async Task<Result> EnsureMemberAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default) =>
    await groupRepository.IsMemberAsync(groupId, userId, cancellationToken) ? Result.Success() : GroupErrors.NotFound;

  public async Task<Result<string>> GetMemberDisplayNameAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default)
  {
    var (isMember, displayName) = await groupRepository.GetMemberDisplayNameAsync(groupId, userId, cancellationToken);
    return isMember ? displayName : GroupErrors.NotFound;
  }
}
