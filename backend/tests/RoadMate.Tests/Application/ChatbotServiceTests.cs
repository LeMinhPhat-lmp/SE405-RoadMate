using System;
using System.Linq;
using System.Threading.Tasks;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;
using RoadMate.Infrastructure.Chatbot;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public sealed class ChatbotServiceTests
{
  [Fact]
  public async Task Ask_creates_session_injects_safe_trip_context_and_persists_multi_turn_history()
  {
    var world = new World();
    var user = world.AddUser("Nguyễn Văn An", phone: "0909111222");
    user.UpdateProfile(new ProfileUpdate(
      Name: "Nguyễn Văn An",
      AvatarUrl: null,
      BloodType: "AB-",
      MedicalNotes: "SENSITIVE_MEDICAL_SECRET",
      VehicleType: "motorbike",
      PlateNumber: "59A1-999.99",
      IdleMinutes: null,
      CrashSensitivity: null,
      Language: "vi",
      Theme: null,
      FcmToken: null)).ThrowIfFailed();

    var trip = Make.DraftTrip(user.Id);
    world.Trips.Add(trip);

    var chatbotSvc = world.Get<IChatbotService>();
    var sessionSvc = world.Get<IChatbotSessionService>();

    world.Llm.NextReply = "Bạn nên kiểm tra lốp, mang áo mưa và nghỉ giữa đường ở Bảo Lộc.";
    var turn1 = (await chatbotSvc.AskAsync(
      user.Id,
      new AskChatbotRequest("Đi Đà Lạt cần chuẩn bị gì?", SessionId: null, TripId: trip.Id))).ThrowIfFailed().Value;

    Assert.Equal("Đi Đà Lạt cần chuẩn bị gì?", turn1.Session.Title);
    Assert.Equal(trip.Id, turn1.Session.TripId);
    Assert.Equal(2, turn1.Session.MessageCount);
    Assert.Equal("user", turn1.UserMessage.Role);
    Assert.Equal("assistant", turn1.AssistantMessage.Role);
    Assert.True(turn1.AssistantMessage.SentAt > turn1.UserMessage.SentAt);
    Assert.Equal(120, turn1.AssistantMessage.PromptTokens);
    Assert.Equal(45, turn1.AssistantMessage.CompletionTokens);

    // Verify system prompt has trip & vehicle context, NEVER sensitive medical/phone/plate fields
    var firstLlmReq = Assert.Single(world.Llm.Requests);
    Assert.Contains(trip.Title, firstLlmReq.SystemPrompt);
    Assert.Contains(trip.OriginName, firstLlmReq.SystemPrompt);
    Assert.Contains(trip.DestName, firstLlmReq.SystemPrompt);
    Assert.Contains("motorbike", firstLlmReq.SystemPrompt);
    Assert.DoesNotContain("SENSITIVE_MEDICAL_SECRET", firstLlmReq.SystemPrompt);
    Assert.DoesNotContain("0909111222", firstLlmReq.SystemPrompt);
    Assert.DoesNotContain("59A1-999.99", firstLlmReq.SystemPrompt);
    Assert.DoesNotContain("AB-", firstLlmReq.SystemPrompt);
    Assert.Single(firstLlmReq.Messages);
    Assert.Equal(ChatbotMessageRole.User, firstLlmReq.Messages[0].Role);

    // Second turn continues same session and sends conversation history
    world.Clock.Advance(TimeSpan.FromMinutes(2));
    world.Llm.NextReply = "Đoạn đèo Bảo Lộc thường có sương mù buổi sớm, nên đi chậm và bật đèn chiếu gần.";
    var turn2 = (await chatbotSvc.AskAsync(
      user.Id,
      new AskChatbotRequest("Qua đèo Bảo Lộc cần lưu ý gì?", SessionId: turn1.Session.Id))).ThrowIfFailed().Value;

    Assert.Equal(turn1.Session.Id, turn2.Session.Id);
    Assert.Equal(4, turn2.Session.MessageCount);

    var secondLlmReq = world.Llm.Requests[1];
    Assert.Equal(3, secondLlmReq.Messages.Count);
    Assert.Equal(ChatbotMessageRole.User, secondLlmReq.Messages[0].Role);
    Assert.Equal("Đi Đà Lạt cần chuẩn bị gì?", secondLlmReq.Messages[0].Content);
    Assert.Equal(ChatbotMessageRole.Assistant, secondLlmReq.Messages[1].Role);
    Assert.Equal(ChatbotMessageRole.User, secondLlmReq.Messages[2].Role);
    Assert.Equal("Qua đèo Bảo Lộc cần lưu ý gì?", secondLlmReq.Messages[2].Content);

    // Listing messages returns chronological ascending order with cursor pagination
    var page1 = (await sessionSvc.ListMessagesAsync(user.Id, turn1.Session.Id, null, 2)).ThrowIfFailed().Value;
    Assert.Equal(2, page1.Items.Count);
    Assert.True(page1.HasMore);
    Assert.Equal("user", page1.Items[0].Role);
    Assert.Equal("assistant", page1.Items[1].Role);

    var page2 = (await sessionSvc.ListMessagesAsync(user.Id, turn1.Session.Id, page1.NextCursor, 2)).ThrowIfFailed().Value;
    Assert.Equal(2, page2.Items.Count);
    Assert.False(page2.HasMore);
    Assert.Equal("Qua đèo Bảo Lộc cần lưu ý gì?", page2.Items[0].Content);
  }

  [Fact]
  public async Task Llm_failure_does_not_persist_orphan_session_or_messages()
  {
    var world = new World();
    var user = world.AddUser();
    world.Llm.Handler = _ => LlmHttpErrors.NotConfigured;

    var chatbotSvc = world.Get<IChatbotService>();
    (await chatbotSvc.AskAsync(user.Id, new AskChatbotRequest("Gợi ý cung đường"))).ShouldFailWith("LLM_NOT_CONFIGURED");

    Assert.Empty(world.ChatbotSessions);
    Assert.Empty(world.ChatbotMessages);
  }

  [Fact]
  public async Task Sessions_are_isolated_per_user_and_reject_inaccessible_trips()
  {
    var world = new World();
    var owner = world.AddUser("Owner");
    var stranger = world.AddUser("Stranger");
    var privateTrip = Make.DraftTrip(owner.Id);
    world.Trips.Add(privateTrip);

    var sessionSvc = world.Get<IChatbotSessionService>();
    var chatbotSvc = world.Get<IChatbotService>();

    // Stranger cannot attach owner's private trip
    (await sessionSvc.CreateSessionAsync(stranger.Id, new CreateChatbotSessionRequest("Test", privateTrip.Id)))
      .ShouldFailWith("TRIP_NOT_FOUND");
    (await chatbotSvc.AskAsync(stranger.Id, new AskChatbotRequest("Hỏi về chuyến bí mật", TripId: privateTrip.Id)))
      .ShouldFailWith("TRIP_NOT_FOUND");

    // Owner creates session; stranger cannot read, send, list messages, or delete it
    var session = (await sessionSvc.CreateSessionAsync(owner.Id, new CreateChatbotSessionRequest("Phiên riêng", privateTrip.Id)))
      .ThrowIfFailed().Value;

    (await sessionSvc.GetSessionAsync(stranger.Id, session.Id)).ShouldFailWith("CHATBOT_SESSION_NOT_FOUND");
    (await sessionSvc.ListMessagesAsync(stranger.Id, session.Id, null, 10)).ShouldFailWith("CHATBOT_SESSION_NOT_FOUND");
    (await chatbotSvc.SendMessageAsync(stranger.Id, session.Id, new SendChatbotMessageRequest("Hello")))
      .ShouldFailWith("CHATBOT_SESSION_NOT_FOUND");
    (await sessionSvc.DeleteSessionAsync(stranger.Id, session.Id)).ShouldFailWith("CHATBOT_SESSION_NOT_FOUND");

    // Owner deletes session -> no longer visible
    (await sessionSvc.DeleteSessionAsync(owner.Id, session.Id)).ThrowIfFailed();
    (await sessionSvc.GetSessionAsync(owner.Id, session.Id)).ShouldFailWith("CHATBOT_SESSION_NOT_FOUND");
    var listed = (await sessionSvc.ListSessionsAsync(owner.Id, null, 10)).ThrowIfFailed().Value;
    Assert.Empty(listed.Items);
  }
}
