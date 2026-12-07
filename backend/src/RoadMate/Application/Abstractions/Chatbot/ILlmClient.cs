using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Abstractions.Chatbot;

public sealed record LlmChatMessage(ChatbotMessageRole Role, string Content);

public sealed record LlmCompletionRequest(
  string SystemPrompt,
  IReadOnlyList<LlmChatMessage> Messages,
  string? Model = null,
  double? Temperature = null,
  int? MaxOutputTokens = null);

public sealed record LlmCompletionResponse(
  string Content,
  string Model,
  int? PromptTokens,
  int? CompletionTokens);

public interface ILlmClient
{
  Task<Result<LlmCompletionResponse>> CompleteAsync(LlmCompletionRequest request, CancellationToken cancellationToken = default);
}
