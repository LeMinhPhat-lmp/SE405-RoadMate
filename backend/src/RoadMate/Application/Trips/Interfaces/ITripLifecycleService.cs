using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Trips.Interfaces;

/// <summary>Vòng đời chuyến: Draft -> Active -> Finished, cùng chế độ Nghỉ chân khi đang đi.</summary>
public interface ITripLifecycleService
{
  Task<Result<StartTripResponse>> StartAsync(Guid userId, Guid tripId, StartTripRequest request, CancellationToken cancellationToken);
  Task<Result<TripSummaryResponse>> FinishAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<TripSummaryResponse>> SummaryAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<TripResponse>> SetRestAsync(Guid userId, Guid tripId, int restDurationMinutes, CancellationToken cancellationToken);
  Task<Result<TripResponse>> ClearRestAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  /// <summary>Chủ chuyến báo "vẫn đang đi": dời giờ dự kiến về, reset nhắc về trễ và đóng cảnh báo lateReturn đang mở.</summary>
  Task<Result<TripResponse>> ExtendReturnAsync(Guid userId, Guid tripId, DateTime expectedReturnTime, CancellationToken cancellationToken);
}
