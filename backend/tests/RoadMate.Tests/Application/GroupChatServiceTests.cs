using System;
using System.Linq;
using System.Threading.Tasks;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Implements;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Groups.Validators;
using RoadMate.Domain.Groups;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public class GroupChatServiceTests
{
  [Fact]
  public async Task SendMessage_supports_all_four_types_replies_and_pushes()
  {
    var world = new World();
    var leader = world.AddUser("Trưởng đoàn Minh", fcm: "fcm-leader");
    var member = world.AddUser("Thành viên An", fcm: "fcm-member");
    var group = Make.Group(leader.Id, "Đoàn Hải Vân");
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var messageService = world.Get<IGroupMessageService>();

    // 1. Backward-compatible QuickType-only payload
    var quickOutcome = (await messageService.SendMessageAsync(member.Id, group.Id, new SendGroupMessageRequest("need_help"))).ThrowIfFailed().Value;
    Assert.False(quickOutcome.IsDuplicate);
    Assert.Equal("quick", quickOutcome.Message.Type);
    Assert.Equal("need_help", quickOutcome.Message.QuickType);
    Assert.Contains(world.Push.Calls, call =>
      call.Users.SequenceEqual([leader.Id]) &&
      call.Content.Data["priority"] == "urgent" &&
      call.Content.Data["quickType"] == "need_help");

    // 2. Text message replying to quick message
    world.Clock.Advance(TimeSpan.FromSeconds(10));
    var textOutcome = (await messageService.SendMessageAsync(leader.Id, group.Id, new SendGroupMessageRequest(
      Type: "text",
      Text: "Đợi ở chân đèo nhé",
      ReplyToMessageId: quickOutcome.Message.Id,
      ClientId: "client-text-1"))).ThrowIfFailed().Value;
    Assert.Equal("text", textOutcome.Message.Type);
    Assert.Equal("Đợi ở chân đèo nhé", textOutcome.Message.Text);
    Assert.NotNull(textOutcome.Message.ReplyTo);
    Assert.Equal(quickOutcome.Message.Id, textOutcome.Message.ReplyTo!.Id);
    Assert.Contains(world.Push.Calls, call =>
      call.Users.SequenceEqual([member.Id]) &&
      call.Content.Data["priority"] == "normal" &&
      call.Content.Data["messageType"] == "text");

    // 3. Image message with signed download URL
    world.Clock.Advance(TimeSpan.FromSeconds(10));
    var mediaPath = $"groups/{group.Id}/chat/{member.FirebaseUid}/{Guid.NewGuid():N}.jpg";
    var imageOutcome = (await messageService.SendMessageAsync(member.Id, group.Id, new SendGroupMessageRequest(
      Type: "image",
      MediaPath: mediaPath,
      Text: "Sương mù dày"))).ThrowIfFailed().Value;
    Assert.Equal("image", imageOutcome.Message.Type);
    Assert.StartsWith("https://storage.test/dl/", imageOutcome.Message.MediaUrl);
    Assert.Equal("Sương mù dày", imageOutcome.Message.Text);

    // 4. Location message
    world.Clock.Advance(TimeSpan.FromSeconds(10));
    var locationOutcome = (await messageService.SendMessageAsync(member.Id, group.Id, new SendGroupMessageRequest(
      Type: "location",
      Lat: 16.1972,
      Lng: 108.1306,
      PlaceName: "Hải Vân Quan"))).ThrowIfFailed().Value;
    Assert.Equal("location", locationOutcome.Message.Type);
    Assert.Equal(16.1972, locationOutcome.Message.Lat);
    Assert.Equal(108.1306, locationOutcome.Message.Lng);
    Assert.Equal("Hải Vân Quan", locationOutcome.Message.PlaceName);

    Assert.Equal(4, world.ChatBroadcaster.BroadcastMessages.Count);
  }

  [Fact]
  public async Task SendMessage_enforces_clientId_idempotency_and_unique_race_recovery()
  {
    var world = new World();
    var leader = world.AddUser("Leader", fcm: "fcm-1");
    var member = world.AddUser("Member", fcm: "fcm-2");
    var group = Make.Group(leader.Id);
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var messageService = world.Get<IGroupMessageService>();
    var request = new SendGroupMessageRequest(Type: "text", Text: "Đi thôi", ClientId: "retry-key-1");

    var first = (await messageService.SendMessageAsync(member.Id, group.Id, request)).ThrowIfFailed().Value;
    Assert.False(first.IsDuplicate);

    // Second send with same clientId returns duplicate without rebroadcast/repush
    var second = (await messageService.SendMessageAsync(member.Id, group.Id, request)).ThrowIfFailed().Value;
    Assert.True(second.IsDuplicate);
    Assert.Equal(first.Message.Id, second.Message.Id);
    Assert.Single(world.Messages);
    Assert.Single(world.ChatBroadcaster.BroadcastMessages);
    Assert.Single(world.Push.Calls);

    // Simulate race condition on unique index (GroupId, SenderId, ClientId)
    var raceClientId = "race-key-2";
    var preExisting = GroupMessage.CreateText(group.Id, member.Id, "Tin đã ghi trước", clientId: raceClientId).ThrowIfFailed().Value;
    world.OnBeforeSave = () =>
    {
      world.Messages.Add(preExisting);
    };
    world.ThrowUniqueOnNextSave = true;

    var raceOutcome = (await messageService.SendMessageAsync(member.Id, group.Id, new SendGroupMessageRequest(
      Type: "text",
      Text: "Tin đua",
      ClientId: raceClientId))).ThrowIfFailed().Value;
    Assert.True(raceOutcome.IsDuplicate);
    Assert.Equal(preExisting.Id, raceOutcome.Message.Id);
  }

  [Fact]
  public async Task Reply_to_other_group_fails_and_delete_tombstones_message_and_masks_reply_preview()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var sender = world.AddUser("Sender");
    var otherMember = world.AddUser("OtherMember");
    var groupA = Make.Group(leader.Id, "Nhóm A");
    groupA.Join(sender.Id, world.Clock.Now).ThrowIfFailed();
    groupA.Join(otherMember.Id, world.Clock.Now).ThrowIfFailed();
    var groupB = Make.Group(leader.Id, "Nhóm B");
    groupB.Join(sender.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.AddRange([groupA, groupB]);

    var messageService = world.Get<IGroupMessageService>();
    var queryService = world.Get<IGroupMessageQueryService>();

    var messageInGroupB = (await messageService.SendMessageAsync(sender.Id, groupB.Id, new SendGroupMessageRequest(Type: "text", Text: "Nhóm B"))).ThrowIfFailed().Value;
    (await messageService.SendMessageAsync(sender.Id, groupA.Id, new SendGroupMessageRequest(
      Type: "text",
      Text: "Trả lời chéo nhóm",
      ReplyToMessageId: messageInGroupB.Message.Id))).ShouldFailWith("REPLY_TARGET_NOT_FOUND");

    world.Clock.Advance(TimeSpan.FromSeconds(5));
    var parent = (await messageService.SendMessageAsync(sender.Id, groupA.Id, new SendGroupMessageRequest(Type: "text", Text: "Tin gốc nhạy cảm"))).ThrowIfFailed().Value;
    world.Clock.Advance(TimeSpan.FromSeconds(5));
    var reply = (await messageService.SendMessageAsync(otherMember.Id, groupA.Id, new SendGroupMessageRequest(
      Type: "text",
      Text: "Ok bạn",
      ReplyToMessageId: parent.Message.Id))).ThrowIfFailed().Value;
    Assert.Equal(parent.Message.Id, reply.Message.ReplyTo?.Id);

    // Non-sender non-leader forbidden
    (await messageService.DeleteMessageAsync(otherMember.Id, groupA.Id, parent.Message.Id)).ShouldFailWith("FORBIDDEN_MESSAGE_DELETE");

    // Sender deletes parent
    (await messageService.DeleteMessageAsync(sender.Id, groupA.Id, parent.Message.Id)).ThrowIfFailed();
    Assert.Single(world.ChatBroadcaster.BroadcastDeletes);

    // Paged query returns tombstone & masked reply preview
    var page = (await queryService.ListMessagesPageAsync(leader.Id, groupA.Id, cursor: null, limit: 20)).ThrowIfFailed().Value;
    Assert.Equal(2, page.Items.Count);
    var tombstonedParent = page.Items[0];
    Assert.True(tombstonedParent.IsDeleted);
    Assert.Null(tombstonedParent.Text);
    Assert.Null(tombstonedParent.QuickType);
    Assert.Null(tombstonedParent.MediaUrl);
    Assert.Null(tombstonedParent.Lat);
    Assert.Null(tombstonedParent.Lng);
    Assert.Null(tombstonedParent.PlaceName);

    var childReply = page.Items[1];
    Assert.NotNull(childReply.ReplyTo);
    Assert.DoesNotContain("nhạy cảm", childReply.ReplyTo!.Preview);
  }

  [Fact]
  public async Task GroupChatMediaService_and_GroupAccessService_and_validators_enforce_rules()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var outsider = world.AddUser("Outsider");
    var group = Make.Group(leader.Id);
    world.Groups.Add(group);

    var accessService = world.Get<IGroupAccessService>();
    (await accessService.EnsureMemberAsync(leader.Id, group.Id)).ThrowIfFailed();
    (await accessService.EnsureMemberAsync(outsider.Id, group.Id)).ShouldFailWith("GROUP_NOT_FOUND");

    var mediaService = world.Get<IGroupChatMediaService>();
    (await mediaService.CreateUploadUrlAsync(outsider.Id, group.Id, new ChatMediaUploadUrlRequest("image/jpeg", 1024))).ShouldFailWith("GROUP_NOT_FOUND");
    (await mediaService.CreateUploadUrlAsync(leader.Id, group.Id, new ChatMediaUploadUrlRequest("video/mp4", 1024))).ShouldFailWith("UNSUPPORTED_CONTENT_TYPE");
    (await mediaService.CreateUploadUrlAsync(leader.Id, group.Id, new ChatMediaUploadUrlRequest("image/png", GroupChatMediaService.MaxChatImageBytes + 1))).ShouldFailWith("FILE_TOO_LARGE");

    var uploadUrl = (await mediaService.CreateUploadUrlAsync(leader.Id, group.Id, new ChatMediaUploadUrlRequest("image/webp", 2_000_000))).ThrowIfFailed().Value;
    Assert.StartsWith($"groups/{group.Id}/chat/{leader.FirebaseUid}/", uploadUrl.MediaPath);
    Assert.EndsWith(".webp", uploadUrl.MediaPath);

    // Validators
    var messageValidator = new SendGroupMessageRequestValidator();
    messageValidator.Validate(new SendGroupMessageRequest(Type: "unknown")).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    messageValidator.Validate(new SendGroupMessageRequest(Type: "text", Text: "   ")).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    messageValidator.Validate(new SendGroupMessageRequest(Type: "image", MediaPath: null)).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    messageValidator.Validate(new SendGroupMessageRequest(Type: "location", Lat: 95, Lng: 100)).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    Assert.True(messageValidator.Validate(new SendGroupMessageRequest("rest")).IsValid);
    Assert.True(messageValidator.Validate(new SendGroupMessageRequest(Type: "text", Text: "hello")).IsValid);

    var uploadValidator = new ChatMediaUploadUrlRequestValidator();
    uploadValidator.Validate(new ChatMediaUploadUrlRequest("application/pdf", 100)).ShouldFailWith("UNSUPPORTED_CONTENT_TYPE");
    uploadValidator.Validate(new ChatMediaUploadUrlRequest("image/jpeg", GroupChatMediaService.MaxChatImageBytes + 1)).ShouldFailWith("FILE_TOO_LARGE");
    Assert.True(uploadValidator.Validate(new ChatMediaUploadUrlRequest("image/jpeg", 1024)).IsValid);
  }

  [Fact]
  public async Task Removing_or_leaving_group_triggers_RemoveUserFromGroupChannelAsync()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var kickedMember = world.AddUser("Kicked");
    var leavingMember = world.AddUser("Leaver");
    var group = Make.Group(leader.Id, "Đoàn Test");
    group.Join(kickedMember.Id, world.Clock.Now).ThrowIfFailed();
    group.Join(leavingMember.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var groupService = world.Get<IGroupService>();

    (await groupService.RemoveMemberAsync(leader.Id, group.Id, kickedMember.Id, default)).ThrowIfFailed();
    Assert.Contains((group.Id, kickedMember.Id), world.ChatBroadcaster.RemovedUsers);

    (await groupService.LeaveAsync(leavingMember.Id, group.Id, default)).ThrowIfFailed();
    Assert.Contains((group.Id, leavingMember.Id), world.ChatBroadcaster.RemovedUsers);
    Assert.Equal(2, world.ChatBroadcaster.RemovedUsers.Count);
  }
}
