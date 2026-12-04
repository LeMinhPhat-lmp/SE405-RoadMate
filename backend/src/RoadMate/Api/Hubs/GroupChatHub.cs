using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using RoadMate.Api.Auth;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Groups;

namespace RoadMate.Api.Hubs;

[Authorize]
public sealed class GroupChatHub(
  IGroupAccessService groupAccessService,
  IGroupMessageService groupMessageService,
  GroupChatConnectionRegistry groupChatConnectionRegistry,
  TimeProvider timeProvider,
  ILogger<GroupChatHub> logger) : Hub
{
  private static readonly TimeSpan TypingThrottleInterval = TimeSpan.FromSeconds(1);

  public static string ChannelName(Guid groupId) => $"group:{groupId}";

  public override async Task OnConnectedAsync()
  {
    ResolveUserId();
    await base.OnConnectedAsync();
  }

  public async Task JoinGroupChannel(Guid groupId)
  {
    var userId = ResolveUserId();
    var accessResult = await groupAccessService.GetMemberDisplayNameAsync(userId, groupId, Context.ConnectionAborted);
    if (accessResult.IsFailure)
    {
      throw new HubException(accessResult.Error.Code);
    }

    var channelName = ChannelName(groupId);
    await Groups.AddToGroupAsync(Context.ConnectionId, channelName, Context.ConnectionAborted);
    groupChatConnectionRegistry.RegisterJoin(Context.ConnectionId, userId, groupId);

    await Clients.Group(channelName).SendAsync(
      "MemberPresenceChanged",
      new
      {
        groupId,
        userId,
        isOnline = true,
        timestamp = timeProvider.GetUtcNow()
      },
      Context.ConnectionAborted);
  }

  public async Task LeaveGroupChannel(Guid groupId)
  {
    var userId = ResolveUserId();
    if (!groupChatConnectionRegistry.TryUnregisterLeave(Context.ConnectionId, groupId))
    {
      return;
    }

    var channelName = ChannelName(groupId);
    await Groups.RemoveFromGroupAsync(Context.ConnectionId, channelName, Context.ConnectionAborted);

    await Clients.Group(channelName).SendAsync(
      "MemberPresenceChanged",
      new
      {
        groupId,
        userId,
        isOnline = false,
        timestamp = timeProvider.GetUtcNow()
      },
      Context.ConnectionAborted);
  }

  public async Task SendTyping(Guid groupId, bool isTyping)
  {
    var userId = ResolveUserId();
    var accessResult = await groupAccessService.GetMemberDisplayNameAsync(userId, groupId, Context.ConnectionAborted);
    if (accessResult.IsFailure)
    {
      throw new HubException(accessResult.Error.Code);
    }

    if (isTyping && !groupChatConnectionRegistry.TryAcquireTypingSlot(
          Context.ConnectionId,
          userId,
          groupId,
          timeProvider.GetUtcNow(),
          TypingThrottleInterval))
    {
      return;
    }

    await Clients.OthersInGroup(ChannelName(groupId)).SendAsync(
      "MemberTyping",
      new
      {
        groupId,
        userId,
        userName = accessResult.Value,
        isTyping
      },
      Context.ConnectionAborted);
  }

  public async Task<GroupMessageDto> SendMessage(Guid groupId, SendGroupMessageRequest request)
  {
    if (request is null)
    {
      throw new HubException(GroupErrors.InvalidMessagePayload.Code);
    }

    var userId = ResolveUserId();
    var sendResult = await groupMessageService.SendMessageAsync(userId, groupId, request, Context.ConnectionAborted);
    if (sendResult.IsFailure)
    {
      throw new HubException(sendResult.Error.Code);
    }
    return sendResult.Value.Message;
  }

  public override async Task OnDisconnectedAsync(Exception? exception)
  {
    var (registeredUserId, joinedGroupIds) = groupChatConnectionRegistry.RemoveConnection(Context.ConnectionId);
    if (joinedGroupIds.Count > 0)
    {
      var resolvedUserId = registeredUserId ??
        (Guid.TryParse(Context.User?.FindFirstValue(UserClaims.InternalId), out var parsedUserId) ? parsedUserId : (Guid?)null);
      if (resolvedUserId is { } userId)
      {
        var disconnectedAt = timeProvider.GetUtcNow();
        foreach (var groupId in joinedGroupIds)
        {
          try
          {
            await Clients.Group(ChannelName(groupId)).SendAsync(
              "MemberPresenceChanged",
              new
              {
                groupId,
                userId,
                isOnline = false,
                timestamp = disconnectedAt
              },
              CancellationToken.None);
          }
          catch (Exception broadcastException)
          {
            logger.LogDebug(broadcastException, "Không thể phát sự kiện ngắt kết nối cho nhóm {GroupId}", groupId);
          }
        }
      }
    }

    await base.OnDisconnectedAsync(exception);
  }

  private Guid ResolveUserId()
  {
    var internalUserId = Context.User?.FindFirstValue(UserClaims.InternalId);
    if (!Guid.TryParse(internalUserId, out var userId))
    {
      throw new HubException("USER_NOT_SYNCED");
    }
    return userId;
  }
}
