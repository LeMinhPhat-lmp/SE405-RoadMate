using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Groups.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupJoinRequestService(
  IGroupRepository groupRepository,
  IGroupJoinRequestRepository joinRequestRepository,
  IUserRepository userRepository,
  IUnitOfWork unitOfWork,
  IPushNotifier pushNotifier,
  TimeProvider timeProvider,
  ILogger<GroupJoinRequestService> logger) : IGroupJoinRequestService
{
  public async Task<Result<GroupJoinRequestResponse>> SubmitAsync(
    Guid applicantUserId,
    Guid groupId,
    CreateJoinRequestRequest request,
    CancellationToken cancellationToken)
  {
    var applicant = await userRepository.GetByIdAsync(applicantUserId, cancellationToken: cancellationToken);
    if (applicant is null) return Errors.UserNotSynced;

    Guid? leaderToNotifyId = null;
    string? groupNameForPush = null;

    var submitResult = await OptimisticRetry.RunAsync(unitOfWork, async retryCancellationToken =>
    {
      leaderToNotifyId = null;
      groupNameForPush = null;

      var group = await groupRepository.GetWithMembersAsync(groupId, retryCancellationToken);
      if (group is null || group.Visibility != GroupVisibility.Public) return GroupErrors.NotFound;
      if (group.Status == GroupStatus.Closed) return GroupErrors.Closed;
      if (group.Status != GroupStatus.Open) return GroupErrors.GroupNotOpen;
      if (group.IsMember(applicantUserId)) return GroupErrors.AlreadyMember;
      if (group.Members.Count >= group.MaxMembers) return GroupErrors.Full(group.MaxMembers);

      var currentTime = timeProvider.GetUtcNow();
      if (!group.RequiresApproval)
      {
        return await InstantJoinAsync(group, applicant, request, currentTime, retryCancellationToken);
      }

      var existingPending = await joinRequestRepository.GetPendingAsync(groupId, applicantUserId, retryCancellationToken);
      if (existingPending is not null) return GroupErrors.JoinRequestAlreadyPending;

      var createPendingResult = GroupJoinRequest.CreatePending(groupId, applicantUserId, request.Message, request.BikeSnapshot);
      if (createPendingResult.IsFailure) return createPendingResult.Error;

      await joinRequestRepository.AddAsync(createPendingResult.Value, retryCancellationToken);
      try
      {
        await unitOfWork.SaveChangesAsync(retryCancellationToken);
      }
      catch (UniqueViolationException)
      {
        unitOfWork.DiscardChanges();
        return GroupErrors.JoinRequestAlreadyPending;
      }

      leaderToNotifyId = group.LeaderId;
      groupNameForPush = group.Name;
      return createPendingResult.Value.ToResponse(applicant);
    }, cancellationToken: cancellationToken);

    if (submitResult.IsSuccess && leaderToNotifyId is { } targetLeaderId && groupNameForPush is not null)
    {
      await NotifyLeaderAsync(targetLeaderId, groupId, groupNameForPush, applicant.Name, submitResult.Value.Id, cancellationToken);
    }

    return submitResult;
  }

  public async Task<Result<IReadOnlyList<MyJoinRequestResponse>>> ListMineAsync(Guid applicantUserId, CancellationToken cancellationToken)
  {
    var joinRequests = await joinRequestRepository.ListByApplicantAsync(applicantUserId, cancellationToken);
    return joinRequests.Select(joinRequest => joinRequest.ToMyJoinRequestResponse()).ToList();
  }

  public async Task<Result> CancelAsync(Guid applicantUserId, Guid groupId, Guid requestId, CancellationToken cancellationToken)
  {
    var joinRequest = await joinRequestRepository.GetByIdAndGroupAsync(requestId, groupId, shouldTrackChanges: true, cancellationToken);
    if (joinRequest is null) return GroupErrors.JoinRequestNotFound;

    var cancelResult = joinRequest.Cancel(applicantUserId, timeProvider.GetUtcNow());
    if (cancelResult.IsFailure) return cancelResult.Error;

    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  public async Task<Result<IReadOnlyList<GroupJoinRequestResponse>>> ListForGroupAsync(
    Guid leaderUserId,
    Guid groupId,
    string? status,
    CancellationToken cancellationToken)
  {
    JoinRequestStatus? parsedStatus = null;
    if (!string.IsNullOrWhiteSpace(status))
    {
      if (!EnumWire.TryParse<JoinRequestStatus>(status.Trim(), out var statusValue)) return GroupErrors.InvalidJoinRequestStatus;
      parsedStatus = statusValue;
    }

    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(leaderUserId)) return GroupErrors.NotFound;
    if (group.LeaderId != leaderUserId) return GroupErrors.NotLeader;

    var joinRequests = await joinRequestRepository.ListByGroupAsync(groupId, parsedStatus, cancellationToken);
    return joinRequests.Select(joinRequest => joinRequest.ToResponse()).ToList();
  }

  public async Task<Result<GroupJoinRequestResponse>> ApproveAsync(
    Guid leaderUserId,
    Guid groupId,
    Guid requestId,
    CancellationToken cancellationToken)
  {
    Guid? approvedApplicantId = null;
    string? approvedGroupName = null;

    var approveResult = await OptimisticRetry.RunAsync(unitOfWork, async retryCancellationToken =>
    {
      approvedApplicantId = null;
      approvedGroupName = null;
      Result<GroupJoinRequestResponse> transactionResult = GroupErrors.JoinRequestNotFound;

      await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
      {
        var group = await groupRepository.GetWithMembersAsync(groupId, transactionCancellationToken);
        if (group is null || !group.IsMember(leaderUserId)) { transactionResult = GroupErrors.NotFound; return; }
        if (group.LeaderId != leaderUserId) { transactionResult = GroupErrors.NotLeader; return; }
        if (group.Status == GroupStatus.Closed) { transactionResult = GroupErrors.Closed; return; }

        var joinRequest = await joinRequestRepository.GetByIdAndGroupAsync(requestId, groupId, shouldTrackChanges: true, transactionCancellationToken);
        if (joinRequest is null) { transactionResult = GroupErrors.JoinRequestNotFound; return; }
        if (joinRequest.Status != JoinRequestStatus.Pending) { transactionResult = GroupErrors.JoinRequestNotPending; return; }
        if (group.IsMember(joinRequest.ApplicantId)) { transactionResult = GroupErrors.AlreadyMember; return; }

        var currentTime = timeProvider.GetUtcNow();
        var joinGroupResult = group.Join(joinRequest.ApplicantId, currentTime);
        if (joinGroupResult.IsFailure) { transactionResult = joinGroupResult.Error; return; }

        var markApprovedResult = joinRequest.Approve(leaderUserId, currentTime);
        if (markApprovedResult.IsFailure) { transactionResult = markApprovedResult.Error; return; }

        try
        {
          await unitOfWork.SaveChangesAsync(transactionCancellationToken);
        }
        catch (UniqueViolationException)
        {
          unitOfWork.DiscardChanges();
          transactionResult = GroupErrors.AlreadyMember;
          return;
        }
        approvedApplicantId = joinRequest.ApplicantId;
        approvedGroupName = group.Name;
        transactionResult = joinRequest.ToResponse();
      }, retryCancellationToken);

      return transactionResult;
    }, cancellationToken: cancellationToken);

    if (approveResult.IsSuccess && approvedApplicantId is { } applicantId && approvedGroupName is not null)
    {
      logger.LogInformation("Yêu cầu tham gia {RequestId} vào nhóm {GroupId} được duyệt bởi {LeaderId}", requestId, groupId, leaderUserId);
      await NotifyJoinDecisionAsync(applicantId, "Yêu cầu tham gia được duyệt", $"Bạn đã được duyệt vào nhóm {approvedGroupName}.", "group_join_approved", groupId, requestId, cancellationToken);
    }

    return approveResult;
  }

  public async Task<Result<GroupJoinRequestResponse>> RejectAsync(Guid leaderUserId, Guid groupId, Guid requestId, RejectJoinRequestRequest? request, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(leaderUserId)) return GroupErrors.NotFound;
    if (group.LeaderId != leaderUserId) return GroupErrors.NotLeader;

    var joinRequest = await joinRequestRepository.GetByIdAndGroupAsync(requestId, groupId, shouldTrackChanges: true, cancellationToken);
    if (joinRequest is null) return GroupErrors.JoinRequestNotFound;

    var rejectResult = joinRequest.Reject(leaderUserId, request?.Reason, timeProvider.GetUtcNow());
    if (rejectResult.IsFailure) return rejectResult.Error;

    await unitOfWork.SaveChangesAsync(cancellationToken);
    logger.LogInformation("Yêu cầu tham gia {RequestId} vào nhóm {GroupId} bị từ chối bởi {LeaderId}", requestId, groupId, leaderUserId);

    var pushBody = string.IsNullOrWhiteSpace(joinRequest.RejectionReason)
      ? $"Yêu cầu tham gia nhóm {group.Name} đã bị từ chối."
      : $"Yêu cầu tham gia nhóm {group.Name} bị từ chối: {joinRequest.RejectionReason}";
    await NotifyJoinDecisionAsync(joinRequest.ApplicantId, "Yêu cầu tham gia bị từ chối", pushBody, "group_join_rejected", groupId, requestId, cancellationToken);
    return joinRequest.ToResponse();
  }

  private async Task<Result<GroupJoinRequestResponse>> InstantJoinAsync(Group group, User applicant, CreateJoinRequestRequest request, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    var joinGroupResult = group.Join(applicant.Id, currentTime);
    if (joinGroupResult.IsFailure) return joinGroupResult.Error;

    var autoApprovedResult = GroupJoinRequest.CreateAutoApproved(group.Id, applicant.Id, request.Message, request.BikeSnapshot, currentTime);
    if (autoApprovedResult.IsFailure) return autoApprovedResult.Error;

    await joinRequestRepository.AddAsync(autoApprovedResult.Value, cancellationToken);
    try { await unitOfWork.SaveChangesAsync(cancellationToken); }
    catch (UniqueViolationException) { unitOfWork.DiscardChanges(); return GroupErrors.AlreadyMember; }
    logger.LogInformation("User {UserId} tự động vào nhóm công khai {GroupId}", applicant.Id, group.Id);
    return autoApprovedResult.Value.ToResponse(applicant);
  }

  private Task NotifyLeaderAsync(Guid leaderId, Guid groupId, string groupName, string applicantName, Guid requestId, CancellationToken cancellationToken) =>
    NotifyJoinDecisionAsync(leaderId, "Yêu cầu tham gia nhóm mới", $"{applicantName} muốn tham gia nhóm {groupName}.", "group_join_request", groupId, requestId, cancellationToken);

  private Task NotifyJoinDecisionAsync(Guid recipientUserId, string title, string body, string eventType, Guid groupId, Guid requestId, CancellationToken cancellationToken) =>
    pushNotifier.NotifyUsersAsync([recipientUserId], new PushContent(title, body, new Dictionary<string, string>
    {
      ["type"] = eventType,
      ["groupId"] = groupId.ToString(),
      ["requestId"] = requestId.ToString()
    }), cancellationToken);
}
