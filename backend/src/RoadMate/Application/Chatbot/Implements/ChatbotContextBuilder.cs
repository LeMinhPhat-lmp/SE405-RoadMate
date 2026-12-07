using System.Text;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Implements;

public sealed class ChatbotContextBuilder(
  IUserRepository userRepository,
  ITripRepository tripRepository,
  ITripAccessPolicy tripAccessPolicy,
  IOptions<LlmOptions> llmOptions) : IChatbotContextBuilder
{
  public const string DefaultSystemPrompt =
    "Bạn là RoadMate AI, trợ lý ảo chuyên hỗ trợ người đi phượt, lái xe máy và ô tô đường dài tại Việt Nam. " +
    "Hãy tư vấn ngắn gọn, thực tế, ưu tiên an toàn giao thông, chuẩn bị hành lý, điểm dừng nghỉ, thời tiết, bảo dưỡng xe và xử lý sự cố trên đường. " +
    "Nếu tình huống là khẩn cấp (tai nạn, chấn thương, nguy hiểm tính mạng), luôn nhắc gọi ngay 113/114/115/112 hoặc kích hoạt SOS trên ứng dụng RoadMate. " +
    "Trả lời cùng ngôn ngữ với người dùng (mặc định tiếng Việt).";

  public async Task<Result<string>> BuildSystemPromptAsync(
    Guid userId,
    Guid? tripId,
    bool requireTripAccess,
    CancellationToken cancellationToken = default)
  {
    var promptBuilder = new StringBuilder();
    var configuredPrompt = llmOptions.Value.SystemPrompt;
    promptBuilder.Append(string.IsNullOrWhiteSpace(configuredPrompt) ? DefaultSystemPrompt : configuredPrompt.Trim());

    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    if (user is not null)
    {
      promptBuilder.AppendLine();
      promptBuilder.AppendLine();
      promptBuilder.Append("Ngữ cảnh người dùng:");
      if (!string.IsNullOrWhiteSpace(user.VehicleType))
        promptBuilder.Append($" phương tiện={user.VehicleType};");
      if (!string.IsNullOrWhiteSpace(user.Language))
        promptBuilder.Append($" ngôn ngữ ưu tiên={user.Language}.");
    }

    if (tripId is { } requestedTripId)
    {
      var trip = await tripRepository.GetByIdWithDetailsAsync(requestedTripId, cancellationToken);
      var canView = trip is not null && await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken);
      if (!canView)
      {
        if (requireTripAccess) return Errors.TripNotFound;
      }
      else
      {
        promptBuilder.AppendLine();
        promptBuilder.AppendLine();
        promptBuilder.Append($"Ngữ cảnh chuyến đi đang hỏi: \"{trip!.Title}\"");
        promptBuilder.Append($" | Điểm đi: {trip.OriginName} | Điểm đến: {trip.DestName}");
        promptBuilder.Append($" | Quãng đường: {trip.DistanceKm:F1} km | Dự kiến: {trip.EtaMinutes} phút");
        promptBuilder.Append($" | Trạng thái: {EnumWire.ToWire(trip.Status)}");
        if (trip.AvoidHighway) promptBuilder.Append(" | Tránh cao tốc");
        if (trip.AvoidToll) promptBuilder.Append(" | Tránh trạm thu phí");

        if (trip.Waypoints.Count > 0)
        {
          var waypointNames = trip.Waypoints
            .OrderBy(waypoint => waypoint.Seq)
            .Select(waypoint => waypoint.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name));
          var joinedWaypoints = string.Join(" -> ", waypointNames);
          if (!string.IsNullOrEmpty(joinedWaypoints))
            promptBuilder.Append($" | Điểm dừng: {joinedWaypoints}");
        }
      }
    }

    return promptBuilder.ToString();
  }
}
