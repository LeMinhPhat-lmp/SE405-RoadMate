using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

/// <summary>Orchestration only; membership/leadership/limits are rules of the <c>Group</c> aggregate.</summary>
public class GroupService(IGroupRepository groupRepository, IUserRepository userRepository, ITripRepository tripRepository, IUnitOfWork unitOfWork, IGroupReadModel groupReadModel,
  TimeProvider timeProvider, ILogger<GroupService> logger) : IGroupService
{
  private const int MaxCodeAttempts = 5;

  public async Task<Result<GroupResponse>> CreateAsync(Guid userId, CreateGroupRequest request, CancellationToken cancellationToken)
  {
    if (await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken) is null) return Errors.UserNotSynced;
    var currentTime = timeProvider.GetUtcNow();
    for (var attemptNumber = 1; attemptNumber <= MaxCodeAttempts; attemptNumber++)
    {
      var createGroupResult = Group.Create(userId, request.Name, request.MeetingName, request.MeetingLat, request.MeetingLng, request.DepartAt.ToUtcOffset(), GroupCode.Generate(), currentTime);
      if (createGroupResult.IsFailure) return createGroupResult.Error;
      await groupRepository.AddAsync(createGroupResult.Value, cancellationToken);
      try { await unitOfWork.SaveChangesAsync(cancellationToken); }
      catch (UniqueViolationException)
      {
        logger.LogWarning("Mã nhóm {Code} bị trùng, thử mã khác (lần {Attempt})", createGroupResult.Value.Code, attemptNumber);
        unitOfWork.DiscardChanges();
        continue;
      }
      logger.LogInformation("Nhóm {GroupId} được tạo bởi {UserId}", createGroupResult.Value.Id, userId);
      return await DtoAsync(createGroupResult.Value.Id, userId, cancellationToken);
    }
    return Error.Failure("CODE_GENERATION_FAILED", "Không tạo được mã nhóm, hãy thử lại.");
  }

  public async Task<Result<GroupResponse>> JoinAsync(Guid userId, JoinGroupRequest request, CancellationToken cancellationToken)
  {
    var normalizedCode = GroupCode.Normalize(request.Code);
    if (normalizedCode is null) return GroupErrors.InvalidCode;

    var joinOutcome = await OptimisticRetry.RunAsync<Guid>(unitOfWork, async retryCancellationToken =>
    {
      var group = await groupRepository.GetByCodeAsync(normalizedCode, retryCancellationToken);
      if (group is null) return GroupErrors.CodeNotFound;
      if (!group.IsMember(userId) && await userRepository.GetByIdAsync(userId, cancellationToken: retryCancellationToken) is null) return Errors.UserNotSynced;
      var joinResult = group.Join(userId, timeProvider.GetUtcNow());
      if (joinResult.IsFailure) return joinResult.Error;
      try { await unitOfWork.SaveChangesAsync(retryCancellationToken); }
      catch (UniqueViolationException) { unitOfWork.DiscardChanges(); } // two concurrent joins by same user: already in
      return group.Id;
    }, cancellationToken: cancellationToken);

    if (joinOutcome.IsFailure) return joinOutcome.Error;
    logger.LogInformation("User {UserId} vào nhóm {GroupId}", userId, joinOutcome.Value);
    return await DtoAsync(joinOutcome.Value, userId, cancellationToken);
  }

  public Task<Result> LeaveAsync(Guid userId, Guid groupId, CancellationToken cancellationToken) =>
    MutateAsync(userId, groupId, isLeaderOnly: false, group => group.Leave(userId, timeProvider.GetUtcNow()), cancellationToken);

  public Task<Result> RemoveMemberAsync(Guid userId, Guid groupId, Guid memberUserId, CancellationToken cancellationToken) =>
    MutateAsync(userId, groupId, isLeaderOnly: true, group => group.RemoveMember(userId, memberUserId, timeProvider.GetUtcNow()), cancellationToken);

  public async Task<Result<List<GroupListItemResponse>>> ListMineAsync(Guid userId, CancellationToken cancellationToken) => (await groupReadModel.ListForUserAsync(userId, cancellationToken)).ToList();

  public async Task<Result<GroupResponse>> GetAsync(Guid userId, Guid groupId, CancellationToken cancellationToken) => await DtoAsync(groupId, userId, cancellationToken);

  public Task<Result<GroupResponse>> SetMeetingPointAsync(Guid userId, Guid groupId, MeetingPointRequest request, CancellationToken cancellationToken) =>
    MutateWithDtoAsync(userId, groupId, group => group.SetMeetingPoint(userId, request.Name, request.Lat, request.Lng, request.DepartAt.ToUtcOffset(), timeProvider.GetUtcNow()), cancellationToken);

  public Task<Result<GroupResponse>> StartAsync(Guid userId, Guid groupId, CancellationToken cancellationToken) =>
    MutateWithDtoAsync(userId, groupId, group => group.Start(userId, timeProvider.GetUtcNow()), cancellationToken);

  public Task<Result> CloseAsync(Guid userId, Guid groupId, CancellationToken cancellationToken) =>
    MutateAsync(userId, groupId, isLeaderOnly: true, group => group.Close(userId, timeProvider.GetUtcNow()), cancellationToken);

  public async Task<Result<GroupResponse>> RegenerateCodeAsync(Guid userId, Guid groupId, CancellationToken cancellationToken)
  {
    for (var attemptNumber = 1; attemptNumber <= MaxCodeAttempts; attemptNumber++)
    {
      var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
      if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
      var regenerateResult = group.RegenerateCode(userId, GroupCode.Generate(), timeProvider.GetUtcNow());
      if (regenerateResult.IsFailure) return regenerateResult.Error;
      try { await unitOfWork.SaveChangesAsync(cancellationToken); return await DtoAsync(groupId, userId, cancellationToken); }
      catch (UniqueViolationException) { unitOfWork.DiscardChanges(); }
    }
    return Error.Failure("CODE_GENERATION_FAILED", "Không tạo được mã nhóm, hãy thử lại.");
  }

  public async Task<Result> AttachTripAsync(Guid userId, Guid tripId, Guid? groupId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (groupId is null) return await SaveAsync(trip.DetachGroup(), cancellationToken);
    var group = await groupRepository.GetWithMembersAsync(groupId.Value, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    if (group.Status == GroupStatus.Closed) return GroupErrors.Closed;
    return await SaveAsync(trip.AttachGroup(group.Id), cancellationToken);
  }

  private async Task<Result> SaveAsync(Result mutationResult, CancellationToken cancellationToken)
  {
    if (mutationResult.IsFailure) return mutationResult;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  /// <summary>Not-a-member always looks like "group not found" (the group's existence is not leaked).</summary>
  private async Task<Result> MutateAsync(Guid userId, Guid groupId, bool isLeaderOnly, Func<Group, Result> mutation, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    if (isLeaderOnly && group.LeaderId != userId) return GroupErrors.NotLeader;
    return await SaveAsync(mutation(group), cancellationToken);
  }

  private async Task<Result<GroupResponse>> MutateWithDtoAsync(Guid userId, Guid groupId, Func<Group, Result> mutation, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    var mutationResult = mutation(group);
    if (mutationResult.IsFailure) return mutationResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return await DtoAsync(groupId, userId, cancellationToken);
  }

  private async Task<Result<GroupResponse>> DtoAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
    await groupReadModel.GetAsync(groupId, userId, cancellationToken) ?? (Result<GroupResponse>)GroupErrors.NotFound;
}
