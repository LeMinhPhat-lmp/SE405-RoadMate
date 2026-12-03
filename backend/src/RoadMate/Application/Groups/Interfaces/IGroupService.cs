using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupService
{
  Task<Result<GroupResponse>> CreateAsync(Guid userId, CreateGroupRequest request, CancellationToken cancellationToken);
  /// <summary>By invite code. Idempotent when already a member.</summary>
  Task<Result<GroupResponse>> JoinAsync(Guid userId, JoinGroupRequest request, CancellationToken cancellationToken);
  Task<Result<List<GroupListItemResponse>>> ListMineAsync(Guid userId, CancellationToken cancellationToken);
  Task<Result<GroupResponse>> GetAsync(Guid userId, Guid groupId, CancellationToken cancellationToken);
  /// <summary>Leader leaving hands over to the earliest-joined member; the last member leaving closes the group.</summary>
  Task<Result> LeaveAsync(Guid userId, Guid groupId, CancellationToken cancellationToken);
  Task<Result> RemoveMemberAsync(Guid userId, Guid groupId, Guid memberUserId, CancellationToken cancellationToken);
  Task<Result<GroupResponse>> SetMeetingPointAsync(Guid userId, Guid groupId, MeetingPointRequest request, CancellationToken cancellationToken);
  /// <summary>open → riding (enables straggler alerts).</summary>
  Task<Result<GroupResponse>> StartAsync(Guid userId, Guid groupId, CancellationToken cancellationToken);
  Task<Result> CloseAsync(Guid userId, Guid groupId, CancellationToken cancellationToken);
  Task<Result<GroupResponse>> RegenerateCodeAsync(Guid userId, Guid groupId, CancellationToken cancellationToken);
  /// <summary>Attach my trip to a group (or detach with null). Needed for heartbeats to update the group map.</summary>
  Task<Result> AttachTripAsync(Guid userId, Guid tripId, Guid? groupId, CancellationToken cancellationToken);
}
