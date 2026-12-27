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
  private static readonly TimeSpan ChatMessageWindow = TimeSpan.FromMinutes(1);
  private const int ChatMessagesPerMinute = 30;

  public static string ChannelName(Guid groupId) => $"group:{groupId}";

  public override async Task OnConnectedAsync()
  {
    var userId = ResolveUserId();
    groupChatConnectionRegistry.RegisterConnected(Context.ConnectionId, userId);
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
    if (!groupChatConnectionRegistry.TryRegisterJoin(Context.ConnectionId, userId, groupId, out var becameOnline))
    {
      await Groups.RemoveFromGroupAsync(Context.ConnectionId, channelName, CancellationToken.None);
      return;
    }

    // Re-verify membership & connection state to close the kick-vs-join and disconnect-vs-join windows.
    var reverifyResult = await groupAccessService.GetMemberDisplayNameAsync(userId, groupId, Context.ConnectionAborted);
    if (reverifyResult.IsFailure ||
        Context.ConnectionAborted.IsCancellationRequested ||
        !groupChatConnectionRegistry.IsConnectionInGroup(Context.ConnectionId, groupId))
    {
      groupChatConnectionRegistry.TryUnregisterLeave(Context.ConnectionId, groupId, out _);
      await Groups.RemoveFromGroupAsync(Context.ConnectionId, channelName, CancellationToken.None);
      if (reverifyResult.IsFailure)
      {
        throw new HubException(reverifyResult.Error.Code);
      }
      return;
    }

    // A new connection missed earlier presence events for the other members.
    await Clients.Caller.SendAsync(
      "GroupPresence",
      new { groupId, userIds = groupChatConnectionRegistry.OnlineMembers(groupId) },
      Context.ConnectionAborted);

    if (becameOnline)
    {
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
  }

  public async Task LeaveGroupChannel(Guid groupId)
  {
    var userId = ResolveUserId();
    if (!groupChatConnectionRegistry.TryUnregisterLeave(Context.ConnectionId, groupId, out var wentOffline))
    {
      return;
    }

    var channelName = ChannelName(groupId);
    await Groups.RemoveFromGroupAsync(Context.ConnectionId, channelName, Context.ConnectionAborted);

    if (wentOffline)
    {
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
  }

  public async Task SendTyping(Guid groupId, bool isTyping)
  {
    var userId = ResolveUserId();
    var accessResult = await groupAccessService.GetMemberDisplayNameAsync(userId, groupId, Context.ConnectionAborted);
    if (accessResult.IsFailure)
    {
      throw new HubException(accessResult.Error.Code);
    }

    if (!groupChatConnectionRegistry.TryAcquireTypingSlot(
          Context.ConnectionId,
          userId,
          groupId,
          isTyping,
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
    if (!groupChatConnectionRegistry.TryAcquireMessageSlot(userId, timeProvider.GetUtcNow(), ChatMessagesPerMinute, ChatMessageWindow))
    {
      throw new HubException("TOO_MANY_REQUESTS");
    }

    var sendResult = await groupMessageService.SendMessageAsync(userId, groupId, request, Context.ConnectionAborted);
    if (sendResult.IsFailure)
    {
      throw new HubException(sendResult.Error.Code);
    }
    return sendResult.Value.Message;
  }

  public override async Task OnDisconnectedAsync(Exception? exception)
  {
    var (registeredUserId, offlineGroupIds) = groupChatConnectionRegistry.RemoveConnection(Context.ConnectionId);
    if (offlineGroupIds.Count > 0)
    {
      var resolvedUserId = registeredUserId ??
        (Guid.TryParse(Context.User?.FindFirstValue(UserClaims.InternalId), out var parsedUserId) ? parsedUserId : (Guid?)null);
      if (resolvedUserId is { } userId)
      {
        var disconnectedAt = timeProvider.GetUtcNow();
        foreach (var groupId in offlineGroupIds)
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
