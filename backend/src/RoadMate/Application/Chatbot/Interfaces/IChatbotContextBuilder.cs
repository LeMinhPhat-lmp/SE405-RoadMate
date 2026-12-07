using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Interfaces;

public interface IChatbotContextBuilder
{
  Task<Result<string>> BuildSystemPromptAsync(Guid userId, Guid? tripId, bool requireTripAccess, CancellationToken cancellationToken = default);
}
