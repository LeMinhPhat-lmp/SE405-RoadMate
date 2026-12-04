using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupAccessService(IGroupRepository groupRepository) : IGroupAccessService
{
  public async Task<Result> EnsureMemberAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    return Result.Success();
  }

  public async Task<Result<string>> GetMemberDisplayNameAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    var groupMember = group?.MemberOf(userId);
    if (groupMember is null) return GroupErrors.NotFound;
    return groupMember.User?.Name ?? string.Empty;
  }
}
