using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Interfaces;

public interface IChatbotService
{
  Task<Result<ChatbotReplyResponse>> SendMessageAsync(Guid userId, Guid sessionId, SendChatbotMessageRequest request, CancellationToken cancellationToken = default);
  Task<Result<ChatbotReplyResponse>> AskAsync(Guid userId, AskChatbotRequest request, CancellationToken cancellationToken = default);
}
