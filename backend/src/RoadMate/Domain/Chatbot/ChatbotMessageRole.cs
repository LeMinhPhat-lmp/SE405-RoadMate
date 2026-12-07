using RoadMate.Domain.Common;

namespace RoadMate.Domain.Chatbot;

public enum ChatbotMessageRole
{
  [WireValue("user")] User,
  [WireValue("assistant")] Assistant
}
