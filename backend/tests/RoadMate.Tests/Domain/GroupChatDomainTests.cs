using System;
using RoadMate.Domain.Groups;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Domain;

public class GroupChatDomainTests
{
  private static readonly DateTimeOffset BaseTime = Make.Now;

  [Fact]
  public void Group_EnsureCanPostMessage_checks_membership_and_closed_status()
  {
    var group = Make.Group();
    var outsiderId = Guid.NewGuid();
    var memberId = Guid.NewGuid();
    group.Join(memberId, BaseTime).ThrowIfFailed();

    group.EnsureCanPostMessage(outsiderId).ShouldFailWith("GROUP_NOT_FOUND");
    group.EnsureCanPostMessage(group.LeaderId).ThrowIfFailed();
    group.EnsureCanPostMessage(memberId).ThrowIfFailed();

    group.Close(group.LeaderId, BaseTime.AddMinutes(1)).ThrowIfFailed();
    group.EnsureCanPostMessage(memberId).ShouldFailWith("GROUP_CLOSED");
  }

  [Fact]
  public void GroupMessage_factories_create_all_four_types_and_enforce_validation()
  {
    var groupId = Guid.NewGuid();
    var senderId = Guid.NewGuid();

    // Quick
    var quickMessage = GroupMessage.CreateQuick(groupId, senderId, "rest", clientId: " c-quick ").ThrowIfFailed().Value;
    Assert.Equal(GroupMessageType.Quick, quickMessage.Type);
    Assert.Equal("rest", quickMessage.QuickType);
    Assert.Equal("Dừng nghỉ", quickMessage.Text);
    Assert.Equal("c-quick", quickMessage.ClientId);
    GroupMessage.CreateQuick(groupId, senderId, "unknown").ShouldFailWith("INVALID_MESSAGE_PAYLOAD");

    // Text
    var textMessage = GroupMessage.CreateText(groupId, senderId, "  Đèo sương mù nhẹ  ", clientId: "c-text").ThrowIfFailed().Value;
    Assert.Equal(GroupMessageType.Text, textMessage.Type);
    Assert.Equal("Đèo sương mù nhẹ", textMessage.Text);
    GroupMessage.CreateText(groupId, senderId, "   ").ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    GroupMessage.CreateText(groupId, senderId, new string('a', GroupMessage.MaxTextLength + 1)).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");

    // Image
    var validPath = $"groups/{groupId}/chat/uid-1/{Guid.NewGuid():N}.jpg";
    var imageMessage = GroupMessage.CreateImage(groupId, senderId, validPath, "  Check-in đỉnh đèo ", clientId: "c-img").ThrowIfFailed().Value;
    Assert.Equal(GroupMessageType.Image, imageMessage.Type);
    Assert.Equal(validPath, imageMessage.MediaPath);
    Assert.Equal("Check-in đỉnh đèo", imageMessage.Text);
    GroupMessage.CreateImage(groupId, senderId, $"groups/{Guid.NewGuid()}/chat/uid-1/a.jpg").ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    GroupMessage.CreateImage(groupId, senderId, $"groups/{groupId}/chat/../secret.jpg").ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    GroupMessage.CreateImage(groupId, senderId, validPath, new string('c', GroupMessage.MaxImageCaptionLength + 1)).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");

    // Location
    var locationMessage = GroupMessage.CreateLocation(groupId, senderId, 16.1972, 108.1306, "  Đỉnh đèo Hải Vân  ", clientId: "c-loc").ThrowIfFailed().Value;
    Assert.Equal(GroupMessageType.Location, locationMessage.Type);
    Assert.Equal(16.1972, locationMessage.Lat);
    Assert.Equal(108.1306, locationMessage.Lng);
    Assert.Equal("Đỉnh đèo Hải Vân", locationMessage.PlaceName);
    GroupMessage.CreateLocation(groupId, senderId, 95, 106).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
    GroupMessage.CreateLocation(groupId, senderId, 16.1, 108.1, new string('p', GroupMessage.MaxPlaceNameLength + 1)).ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
  }

  [Fact]
  public void GroupMessage_MarkDeleted_allows_sender_or_leader_and_is_idempotent()
  {
    var groupId = Guid.NewGuid();
    var leaderId = Guid.NewGuid();
    var senderId = Guid.NewGuid();
    var otherMemberId = Guid.NewGuid();

    var message = GroupMessage.CreateText(groupId, senderId, "Chạy đều nha").ThrowIfFailed().Value;
    message.MarkDeleted(otherMemberId, leaderId, BaseTime).ShouldFailWith("FORBIDDEN_MESSAGE_DELETE");
    Assert.False(message.IsDeleted);

    var firstDeleteAt = BaseTime.AddMinutes(2);
    message.MarkDeleted(senderId, leaderId, firstDeleteAt).ThrowIfFailed();
    Assert.True(message.IsDeleted);
    Assert.Equal(firstDeleteAt, message.DeletedAt);

    // Idempotent even if leader deletes again later
    message.MarkDeleted(leaderId, leaderId, BaseTime.AddMinutes(5)).ThrowIfFailed();
    Assert.Equal(firstDeleteAt, message.DeletedAt);

    // Leader can delete member message directly
    var secondMessage = GroupMessage.CreateText(groupId, senderId, "Tin khác").ThrowIfFailed().Value;
    secondMessage.MarkDeleted(leaderId, leaderId, BaseTime.AddMinutes(3)).ThrowIfFailed();
    Assert.True(secondMessage.IsDeleted);
  }
}
