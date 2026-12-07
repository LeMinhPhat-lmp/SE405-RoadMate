using System;
using RoadMate.Domain.Chatbot;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Domain;

public sealed class ChatbotDomainTests
{
  [Fact]
  public void Session_Create_sets_default_title_and_validates_length()
  {
    var userId = Guid.NewGuid();
    var now = Make.Now;

    var defaultSession = ChatbotSession.Create(userId, null, null, now).ThrowIfFailed().Value;
    Assert.Equal(ChatbotSession.DefaultTitle, defaultSession.Title);
    Assert.Equal(0, defaultSession.MessageCount);
    Assert.Equal(now, defaultSession.LastMessageAt);

    var customSession = ChatbotSession.Create(userId, "  Chuẩn bị đi Đà Lạt  ", null, now).ThrowIfFailed().Value;
    Assert.Equal("Chuẩn bị đi Đà Lạt", customSession.Title);

    ChatbotSession.Create(userId, new string('a', ChatbotSession.MaxTitleLength + 1), null, now)
      .ShouldFailWith("INVALID_CHATBOT_TITLE");
  }

  [Fact]
  public void Session_RecordExchange_auto_titles_only_first_message_on_default_title()
  {
    var now = Make.Now;
    var session = ChatbotSession.Create(Guid.NewGuid(), null, null, now).ThrowIfFailed().Value;

    session.RecordExchange("  Đi   xe máy\nlên Đà Lạt cần chuẩn bị những gì cho an toàn?  ", now.AddMinutes(1));
    Assert.Equal("Đi xe máy lên Đà Lạt cần chuẩn bị những gì cho an toàn?", session.Title);
    Assert.Equal(2, session.MessageCount);
    Assert.Equal(now.AddMinutes(1), session.LastMessageAt);

    // Second exchange does not overwrite auto-title
    session.RecordExchange("Câu hỏi thứ hai", now.AddMinutes(2));
    Assert.Equal("Đi xe máy lên Đà Lạt cần chuẩn bị những gì cho an toàn?", session.Title);
    Assert.Equal(4, session.MessageCount);

    // Long first message is truncated to AutoTitleMaxLength with "..."
    var longSession = ChatbotSession.Create(Guid.NewGuid(), null, null, now).ThrowIfFailed().Value;
    longSession.RecordExchange(new string('x', 120), now);
    Assert.True(longSession.Title.Length <= ChatbotSession.AutoTitleMaxLength);
    Assert.EndsWith("...", longSession.Title);

    // Explicit custom title is preserved
    var customSession = ChatbotSession.Create(Guid.NewGuid(), "Kế hoạch phượt", null, now).ThrowIfFailed().Value;
    customSession.RecordExchange("Câu hỏi đầu tiên", now);
    Assert.Equal("Kế hoạch phượt", customSession.Title);
  }

  [Fact]
  public void Message_factories_validate_content_and_clamp_metadata()
  {
    var sessionId = Guid.NewGuid();
    var now = Make.Now;

    ChatbotMessage.CreateUserMessage(sessionId, "   ", now).ShouldFailWith("CHATBOT_MESSAGE_REQUIRED");
    ChatbotMessage.CreateUserMessage(sessionId, new string('a', ChatbotMessage.MaxUserContentLength + 1), now)
      .ShouldFailWith("CHATBOT_MESSAGE_TOO_LONG");

    var userMsg = ChatbotMessage.CreateUserMessage(sessionId, "  Xin chào  ", now).ThrowIfFailed().Value;
    Assert.Equal(ChatbotMessageRole.User, userMsg.Role);
    Assert.Equal("Xin chào", userMsg.Content);
    Assert.Equal(now, userMsg.SentAt);

    ChatbotMessage.CreateAssistantMessage(sessionId, "   ", now, "m", 1, 1).ShouldFailWith("LLM_EMPTY_RESPONSE");

    var assistantMsg = ChatbotMessage.CreateAssistantMessage(
      sessionId,
      "  Chào bạn!  ",
      now,
      new string('m', 150),
      -5,
      42).ThrowIfFailed().Value;
    Assert.Equal(ChatbotMessageRole.Assistant, assistantMsg.Role);
    Assert.Equal("Chào bạn!", assistantMsg.Content);
    Assert.Equal(ChatbotMessage.MaxModelNameLength, assistantMsg.Model!.Length);
    Assert.Null(assistantMsg.PromptTokens);
    Assert.Equal(42, assistantMsg.CompletionTokens);
  }
}
