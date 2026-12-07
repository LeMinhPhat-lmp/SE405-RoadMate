using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Chatbot;

/// <summary>Mock LLM adapter used only when Llm:Provider=mock for offline development.</summary>
public sealed class MockLlmClient(ILogger<MockLlmClient> logger) : ILlmClient
{
  public const string ModelName = "mock-roadmate";

  public Task<Result<LlmCompletionResponse>> CompleteAsync(
    LlmCompletionRequest request,
    CancellationToken cancellationToken = default)
  {
    var lastUserMessage = request.Messages.LastOrDefault()?.Content ?? string.Empty;
    logger.LogInformation("MockLlmClient đang phản hồi cho câu hỏi dài {Length} ký tự.", lastUserMessage.Length);

    var reply = $"[RoadMate AI - Chế độ mô phỏng] Đã nhận câu hỏi của bạn: \"{lastUserMessage}\". " +
                "Hãy cấu hình Llm:Provider (gemini hoặc openai) và Llm:ApiKey để nhận tư vấn từ mô hình AI thật.";

    return Task.FromResult(Result<LlmCompletionResponse>.Success(
      new LlmCompletionResponse(reply, ModelName, null, null)));
  }
}
