using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Shared;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Api;

[Collection("api")]
[Trait("Category", "Integration")]
public class GroupChatApiTests(ApiFixture fixture)
{
  private sealed record DeletedEventPayload(Guid GroupId, Guid MessageId, DateTimeOffset DeletedAt);
  private sealed record PresenceEventPayload(Guid GroupId, Guid UserId, bool IsOnline, DateTimeOffset Timestamp);

  private static async Task SyncUserAsync(HttpClient client, string name)
  {
    var syncResponse = await client.PostAsJsonAsync("/api/v1/auth/sync", new { fcmToken = (string?)null, name });
    syncResponse.EnsureSuccessStatusCode();
  }

  private HubConnection BuildHubConnection(string devUid) =>
    new HubConnectionBuilder()
      .WithUrl(new Uri(fixture.Factory.Server.BaseAddress, $"/hubs/group-chat?dev_uid={Uri.EscapeDataString(devUid)}"), options =>
      {
        options.HttpMessageHandlerFactory = _ => fixture.Factory.Server.CreateHandler();
        options.WebSocketFactory = async (context, cancellationToken) =>
          await fixture.Factory.Server.CreateWebSocketClient().ConnectAsync(context.Uri, cancellationToken);
      })
      .Build();

  [Fact]
  public async Task Rest_and_SignalR_deliver_rich_messages_reject_non_member_deduplicate_and_delete()
  {
    var leaderUid = "chat-leader-" + Guid.NewGuid().ToString("N")[..6];
    var memberUid = "chat-member-" + Guid.NewGuid().ToString("N")[..6];
    var outsiderUid = "chat-outsider-" + Guid.NewGuid().ToString("N")[..6];

    using var leaderClient = fixture.ClientFor(leaderUid);
    using var memberClient = fixture.ClientFor(memberUid);
    using var outsiderClient = fixture.ClientFor(outsiderUid);

    await SyncUserAsync(leaderClient, "Trưởng đoàn Minh");
    await SyncUserAsync(memberClient, "Thành viên An");
    await SyncUserAsync(outsiderClient, "Người ngoài");

    // Leader creates group and member joins
    var createGroupResponse = await leaderClient.PostAsJsonAsync("/api/v1/groups", new { name = "Đoàn Chat Test" });
    Assert.Equal(HttpStatusCode.Created, createGroupResponse.StatusCode);
    var createdGroup = await createGroupResponse.Content.ReadFromJsonAsync<GroupResponse>();
    Assert.NotNull(createdGroup);

    var joinResponse = await memberClient.PostAsJsonAsync("/api/v1/groups/join", new { code = createdGroup!.Code });
    joinResponse.EnsureSuccessStatusCode();

    // Non-member fails JoinGroupChannel with HubException
    await using var outsiderHub = BuildHubConnection(outsiderUid);
    await outsiderHub.StartAsync();
    var hubException = await Assert.ThrowsAsync<HubException>(() => outsiderHub.InvokeAsync("JoinGroupChannel", createdGroup.Id));
    Assert.Contains("GROUP_NOT_FOUND", hubException.Message);

    // Member joins SignalR channel and listens for MessageReceived and MessageDeleted
    var receivedTcs = new TaskCompletionSource<GroupMessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
    var deletedTcs = new TaskCompletionSource<DeletedEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);

    await using var memberHub = BuildHubConnection(memberUid);
    memberHub.On<GroupMessageDto>("MessageReceived", message => receivedTcs.TrySetResult(message));
    memberHub.On<JsonElement>("MessageDeleted", payload =>
    {
      var deleted = JsonSerializer.Deserialize<DeletedEventPayload>(payload.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
      if (deleted is not null) deletedTcs.TrySetResult(deleted);
    });
    await memberHub.StartAsync();
    await memberHub.InvokeAsync("JoinGroupChannel", createdGroup.Id);

    // Leader sends text message with clientId via REST -> 201 Created + SignalR MessageReceived
    var clientId = "idem-" + Guid.NewGuid().ToString("N")[..8];
    var firstPost = await leaderClient.PostAsJsonAsync($"/api/v1/groups/{createdGroup.Id}/messages", new SendGroupMessageRequest(
      Type: "text",
      Text: "Chào cả đoàn!",
      ClientId: clientId));
    Assert.Equal(HttpStatusCode.Created, firstPost.StatusCode);
    var sentMessage = await firstPost.Content.ReadFromJsonAsync<GroupMessageDto>();
    Assert.NotNull(sentMessage);

    var broadcastMessage = await receivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.Equal(sentMessage!.Id, broadcastMessage.Id);
    Assert.Equal("text", broadcastMessage.Type);
    Assert.Equal("Chào cả đoàn!", broadcastMessage.Text);

    var preview = Assert.Single((await memberClient.GetFromJsonAsync<GroupListItemResponse[]>("/api/v1/groups"))!).LastMessage;
    Assert.Equal(sentMessage.Id, preview!.Id);
    Assert.Equal("Chào cả đoàn!", preview.Text);
    Assert.Empty((await outsiderClient.GetFromJsonAsync<GroupListItemResponse[]>("/api/v1/groups"))!);

    // Duplicate clientId returns 200 OK with same message ID
    var duplicatePost = await leaderClient.PostAsJsonAsync($"/api/v1/groups/{createdGroup.Id}/messages", new SendGroupMessageRequest(
      Type: "text",
      Text: "Chào cả đoàn!",
      ClientId: clientId));
    Assert.Equal(HttpStatusCode.OK, duplicatePost.StatusCode);
    var duplicateMessage = await duplicatePost.Content.ReadFromJsonAsync<GroupMessageDto>();
    Assert.Equal(sentMessage.Id, duplicateMessage!.Id);

    // Member sends location via Hub
    var locationDto = await memberHub.InvokeAsync<GroupMessageDto>("SendMessage", createdGroup.Id, new SendGroupMessageRequest(
      Type: "location",
      Lat: 16.1972,
      Lng: 108.1306,
      PlaceName: "Đỉnh đèo",
      ReplyToMessageId: sentMessage.Id));
    Assert.Equal("location", locationDto.Type);
    Assert.Equal(sentMessage.Id, locationDto.ReplyTo?.Id);

    // Delete first message via REST -> 204 + MessageDeleted SignalR event + tombstone on paged GET
    var deleteResponse = await leaderClient.DeleteAsync($"/api/v1/groups/{createdGroup.Id}/messages/{sentMessage.Id}");
    Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

    var deletedEvent = await deletedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.Equal(createdGroup.Id, deletedEvent.GroupId);
    Assert.Equal(sentMessage.Id, deletedEvent.MessageId);

    var pagedResponse = await memberClient.GetFromJsonAsync<CursorPageResponse<GroupMessageDto>>($"/api/v1/groups/{createdGroup.Id}/messages/paged?limit=30");
    Assert.NotNull(pagedResponse);
    Assert.Equal(2, pagedResponse!.Items.Count);
    Assert.True(pagedResponse.Items[0].IsDeleted);
    Assert.Null(pagedResponse.Items[0].Text);
    Assert.Equal("location", pagedResponse.Items[1].Type);
    var latest = Assert.Single((await memberClient.GetFromJsonAsync<GroupListItemResponse[]>("/api/v1/groups"))!).LastMessage;
    Assert.Equal(locationDto.Id, latest!.Id);
    (await leaderClient.DeleteAsync($"/api/v1/groups/{createdGroup.Id}/messages/{locationDto.Id}")).EnsureSuccessStatusCode();
    Assert.Null(Assert.Single((await memberClient.GetFromJsonAsync<GroupListItemResponse[]>("/api/v1/groups"))!).LastMessage);
  }

  [Fact]
  public async Task Removed_or_left_member_stops_receiving_broadcasts_and_hub_guards_null_and_unjoined_leave()
  {
    var leaderUid = "chat-kick-leader-" + Guid.NewGuid().ToString("N")[..6];
    var kickedUid = "chat-kicked-" + Guid.NewGuid().ToString("N")[..6];
    var leaverUid = "chat-leaver-" + Guid.NewGuid().ToString("N")[..6];

    using var leaderClient = fixture.ClientFor(leaderUid);
    using var kickedClient = fixture.ClientFor(kickedUid);
    using var leaverClient = fixture.ClientFor(leaverUid);

    await SyncUserAsync(leaderClient, "Leader");
    await SyncUserAsync(kickedClient, "Kicked Member");
    await SyncUserAsync(leaverClient, "Leaving Member");

    var createResponse = await leaderClient.PostAsJsonAsync("/api/v1/groups", new { name = "Đoàn Kick Test" });
    createResponse.EnsureSuccessStatusCode();
    var createdGroup = (await createResponse.Content.ReadFromJsonAsync<GroupResponse>())!;

    var kickedJoinResponse = await kickedClient.PostAsJsonAsync("/api/v1/groups/join", new { code = createdGroup.Code });
    kickedJoinResponse.EnsureSuccessStatusCode();
    var afterKickedJoin = (await kickedJoinResponse.Content.ReadFromJsonAsync<GroupResponse>())!;
    var kickedUserId = afterKickedJoin.Members.Single(member => member.UserId != createdGroup.LeaderId).UserId;

    var leaverJoinResponse = await leaverClient.PostAsJsonAsync("/api/v1/groups/join", new { code = createdGroup.Code });
    leaverJoinResponse.EnsureSuccessStatusCode();
    var afterLeaverJoin = (await leaverJoinResponse.Content.ReadFromJsonAsync<GroupResponse>())!;
    var leaverUserId = afterLeaverJoin.Members.Single(member => member.UserId != createdGroup.LeaderId && member.UserId != kickedUserId).UserId;

    var leaderReceived = new ConcurrentQueue<GroupMessageDto>();
    var kickedReceived = new ConcurrentQueue<GroupMessageDto>();
    var leaverReceived = new ConcurrentQueue<GroupMessageDto>();
    var presenceEvents = new ConcurrentQueue<PresenceEventPayload>();

    await using var leaderHub = BuildHubConnection(leaderUid);
    await using var kickedHub = BuildHubConnection(kickedUid);
    await using var leaverHub = BuildHubConnection(leaverUid);

    var leaderJoinedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var kickedJoinedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var firstMessageKickedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var firstMessageLeaverTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var secondMessageLeaderTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var secondMessageLeaverTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var thirdMessageLeaderTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    leaderHub.On<JsonElement>("MemberPresenceChanged", payload =>
    {
      var presence = JsonSerializer.Deserialize<PresenceEventPayload>(payload.GetRawText(), jsonOptions);
      if (presence is null) return;
      presenceEvents.Enqueue(presence);
      if (presence.UserId == createdGroup.LeaderId && presence.IsOnline) leaderJoinedTcs.TrySetResult();
      if (presence.UserId == kickedUserId && presence.IsOnline) kickedJoinedTcs.TrySetResult();
    });

    leaderHub.On<GroupMessageDto>("MessageReceived", message =>
    {
      leaderReceived.Enqueue(message);
      if (message.Text == "Tin 2") secondMessageLeaderTcs.TrySetResult();
      if (message.Text == "Tin 3") thirdMessageLeaderTcs.TrySetResult();
    });
    kickedHub.On<GroupMessageDto>("MessageReceived", message =>
    {
      kickedReceived.Enqueue(message);
      if (message.Text == "Tin 1") firstMessageKickedTcs.TrySetResult();
    });
    leaverHub.On<GroupMessageDto>("MessageReceived", message =>
    {
      leaverReceived.Enqueue(message);
      if (message.Text == "Tin 1") firstMessageLeaverTcs.TrySetResult();
      if (message.Text == "Tin 2") secondMessageLeaverTcs.TrySetResult();
    });

    await leaderHub.StartAsync();
    await kickedHub.StartAsync();
    await leaverHub.StartAsync();

    await leaderHub.InvokeAsync("JoinGroupChannel", createdGroup.Id);
    await leaderJoinedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

    // (c) LeaveGroupChannel on an unjoined group does not broadcast a spurious offline presence event
    await kickedHub.InvokeAsync("LeaveGroupChannel", createdGroup.Id);
    await kickedHub.InvokeAsync("JoinGroupChannel", createdGroup.Id);
    await kickedJoinedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.DoesNotContain(presenceEvents, presence => presence.UserId == kickedUserId && !presence.IsOnline);

    var snapshot = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    leaverHub.On<JsonElement>("GroupPresence", payload => { snapshot.TrySetResult(payload); });
    await leaverHub.InvokeAsync("JoinGroupChannel", createdGroup.Id);
    var presenceSnapshot = await snapshot.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.Equal(createdGroup.Id, presenceSnapshot.GetProperty("groupId").GetGuid());
    var online = presenceSnapshot.GetProperty("userIds").EnumerateArray().Select(user => user.GetGuid()).ToList();
    Assert.Contains(createdGroup.LeaderId, online);
    Assert.Contains(kickedUserId, online);
    Assert.Contains(leaverUserId, online);

    // (b) SendMessage with null payload throws HubException
    var nullPayloadException = await Assert.ThrowsAsync<HubException>(() =>
      leaderHub.InvokeAsync<GroupMessageDto>("SendMessage", createdGroup.Id, (SendGroupMessageRequest)null!));
    Assert.Contains("INVALID_MESSAGE_PAYLOAD", nullPayloadException.Message);

    // First message reaches all three members
    var msg1Response = await leaderClient.PostAsJsonAsync($"/api/v1/groups/{createdGroup.Id}/messages", new SendGroupMessageRequest(Type: "text", Text: "Tin 1"));
    Assert.Equal(HttpStatusCode.Created, msg1Response.StatusCode);
    await Task.WhenAll(
      firstMessageKickedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)),
      firstMessageLeaverTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));

    // (a.1) Leader removes kickedUser -> kickedHub stops receiving subsequent broadcasts
    var removeResponse = await leaderClient.DeleteAsync($"/api/v1/groups/{createdGroup.Id}/members/{kickedUserId}");
    Assert.Equal(HttpStatusCode.NoContent, removeResponse.StatusCode);

    var msg2Response = await leaderClient.PostAsJsonAsync($"/api/v1/groups/{createdGroup.Id}/messages", new SendGroupMessageRequest(Type: "text", Text: "Tin 2"));
    Assert.Equal(HttpStatusCode.Created, msg2Response.StatusCode);
    var msg2 = (await msg2Response.Content.ReadFromJsonAsync<GroupMessageDto>())!;
    await Task.WhenAll(
      secondMessageLeaderTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)),
      secondMessageLeaverTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));

    await kickedHub.InvokeAsync("LeaveGroupChannel", createdGroup.Id);
    await Task.Delay(100);
    Assert.DoesNotContain(kickedReceived, message => message.Id == msg2.Id);

    // (a.2) Leaver leaves group -> leaverHub stops receiving subsequent broadcasts
    var leaveResponse = await leaverClient.PostAsync($"/api/v1/groups/{createdGroup.Id}/leave", content: null);
    Assert.Equal(HttpStatusCode.NoContent, leaveResponse.StatusCode);

    var msg3Response = await leaderClient.PostAsJsonAsync($"/api/v1/groups/{createdGroup.Id}/messages", new SendGroupMessageRequest(Type: "text", Text: "Tin 3"));
    Assert.Equal(HttpStatusCode.Created, msg3Response.StatusCode);
    var msg3 = (await msg3Response.Content.ReadFromJsonAsync<GroupMessageDto>())!;
    await thirdMessageLeaderTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

    await leaverHub.InvokeAsync("LeaveGroupChannel", createdGroup.Id);
    await Task.Delay(100);
    Assert.DoesNotContain(leaverReceived, message => message.Id == msg3.Id);
    Assert.DoesNotContain(kickedReceived, message => message.Id == msg3.Id);
  }
}
