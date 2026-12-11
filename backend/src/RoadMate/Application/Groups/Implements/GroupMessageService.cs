using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupMessageService(
  IGroupRepository groupRepository,
  IGroupMessageRepository groupMessageRepository,
  IUnitOfWork unitOfWork,
  IGroupMessageDispatcher groupMessageDispatcher,
  TimeProvider timeProvider,
  ILogger<GroupMessageService> logger) : IGroupMessageService
{
  public async Task<Result<SendGroupMessageOutcome>> SendMessageAsync(
    Guid userId,
    Guid groupId,
    SendGroupMessageRequest request,
    CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null) return GroupErrors.NotFound;

    var canPostResult = group.EnsureCanPostMessage(userId);
    if (canPostResult.IsFailure) return canPostResult.Error;

    var normalizedClientId = string.IsNullOrWhiteSpace(request.ClientId) ? null : request.ClientId.Trim();
    if (normalizedClientId is { Length: > GroupMessage.MaxClientIdLength })
    {
      return GroupErrors.InvalidMessage($"clientId tối đa {GroupMessage.MaxClientIdLength} ký tự.");
    }

    if (normalizedClientId is not null)
    {
      var existingMessage = await groupMessageRepository.GetByClientIdAsync(groupId, userId, normalizedClientId, cancellationToken);
      if (existingMessage is not null)
      {
        return new SendGroupMessageOutcome(groupMessageDispatcher.MapToDto(existingMessage, group), IsDuplicate: true);
      }
    }

    var messageTypeResult = ResolveMessageType(request);
    if (messageTypeResult.IsFailure) return messageTypeResult.Error;

    GroupMessage? replyTarget = null;
    if (request.ReplyToMessageId is { } replyToMessageId)
    {
      replyTarget = await groupMessageRepository.GetByIdAndGroupAsync(replyToMessageId, groupId, shouldTrackChanges: false, cancellationToken);
      if (replyTarget is null) return GroupErrors.ReplyTargetNotFound;
    }

    var senderFirebaseUid = group.MemberOf(userId)?.User?.FirebaseUid;
    var createResult = await CreateMessageAsync(userId, groupId, senderFirebaseUid, messageTypeResult.Value, request, normalizedClientId, cancellationToken);
    if (createResult.IsFailure) return createResult.Error;

    var createdMessage = createResult.Value;
    await groupMessageRepository.AddAsync(createdMessage, cancellationToken);
    try
    {
      await unitOfWork.SaveChangesAsync(cancellationToken);
    }
    catch (UniqueViolationException) when (normalizedClientId is not null)
    {
      unitOfWork.DiscardChanges();
      var existingAfterRace = await groupMessageRepository.GetByClientIdAsync(groupId, userId, normalizedClientId, cancellationToken);
      if (existingAfterRace is not null)
      {
        return new SendGroupMessageOutcome(groupMessageDispatcher.MapToDto(existingAfterRace, group), IsDuplicate: true);
      }
      throw;
    }

    var messageDto = groupMessageDispatcher.MapToDto(createdMessage, group, replyTarget);
    await groupMessageDispatcher.BroadcastAndNotifyNewMessageAsync(group, createdMessage, messageDto, cancellationToken);
    logger.LogInformation("Tin nhắn {MessageId} ({MessageType}) đã gửi trong nhóm {GroupId} bởi {UserId}", createdMessage.Id, createdMessage.Type, groupId, userId);

    return new SendGroupMessageOutcome(messageDto, IsDuplicate: false);
  }

  public async Task<Result> DeleteMessageAsync(
    Guid userId,
    Guid groupId,
    Guid messageId,
    CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;

    var groupMessage = await groupMessageRepository.GetByIdAndGroupAsync(messageId, groupId, shouldTrackChanges: true, cancellationToken);
    if (groupMessage is null) return GroupErrors.MessageNotFound;

    var wasAlreadyDeleted = groupMessage.IsDeleted;
    var deletedAt = timeProvider.GetUtcNow();
    var markDeletedResult = groupMessage.MarkDeleted(userId, group.LeaderId, deletedAt);
    if (markDeletedResult.IsFailure) return markDeletedResult.Error;

    if (!wasAlreadyDeleted)
    {
      await unitOfWork.SaveChangesAsync(cancellationToken);
      await groupMessageDispatcher.BroadcastDeletedAsync(groupId, messageId, groupMessage.DeletedAt ?? deletedAt, cancellationToken);
      logger.LogInformation("Tin nhắn {MessageId} trong nhóm {GroupId} đã bị xoá bởi {UserId}", messageId, groupId, userId);
    }

    return Result.Success();
  }

  private static Result<GroupMessageType> ResolveMessageType(SendGroupMessageRequest request)
  {
    if (string.IsNullOrWhiteSpace(request.Type))
    {
      if (!string.IsNullOrWhiteSpace(request.QuickType)) return GroupMessageType.Quick;
      return GroupErrors.InvalidMessage("Loại tin nhắn (type) là bắt buộc.");
    }

    if (!EnumWire.TryParse<GroupMessageType>(request.Type.Trim(), out var parsedType))
    {
      return GroupErrors.InvalidMessage("type phải là một trong: quick, text, image, location.");
    }

    return parsedType;
  }

  private async Task<Result<GroupMessage>> CreateMessageAsync(
    Guid userId,
    Guid groupId,
    string? senderFirebaseUid,
    GroupMessageType messageType,
    SendGroupMessageRequest request,
    string? normalizedClientId,
    CancellationToken cancellationToken)
  {
    switch (messageType)
    {
      case GroupMessageType.Quick:
        return GroupMessage.CreateQuick(groupId, userId, request.QuickType, request.ReplyToMessageId, normalizedClientId);

      case GroupMessageType.Text:
        return GroupMessage.CreateText(groupId, userId, request.Text, request.ReplyToMessageId, normalizedClientId);

      case GroupMessageType.Image:
      {
        var imageMessageResult = GroupMessage.CreateImage(groupId, userId, request.MediaPath, request.Text, request.ReplyToMessageId, normalizedClientId, senderFirebaseUid);
        if (imageMessageResult.IsFailure) return imageMessageResult.Error;

        var verifyResult = await groupMessageDispatcher.VerifyImageUploadedAsync(imageMessageResult.Value.MediaPath!, cancellationToken);
        return verifyResult.IsFailure ? verifyResult.Error : imageMessageResult;
      }

      case GroupMessageType.Location:
      {
        if (!request.Lat.HasValue || !request.Lng.HasValue)
        {
          return GroupErrors.InvalidMessage("Tin nhắn vị trí cần có lat và lng hợp lệ.");
        }
        return GroupMessage.CreateLocation(groupId, userId, request.Lat.Value, request.Lng.Value, request.PlaceName, request.ReplyToMessageId, normalizedClientId);
      }

      default:
        return GroupErrors.InvalidMessagePayload;
    }
  }
}
