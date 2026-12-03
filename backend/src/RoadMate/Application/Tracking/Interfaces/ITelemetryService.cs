using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Tracking.Interfaces;

/// <summary>Nhận dữ liệu từ thiết bị trong chuyến: điểm GPS theo lô và heartbeat (vị trí/pin/mạng).</summary>
public interface ITelemetryService
{
  Task<Result> AddPointsAsync(Guid userId, Guid tripId, AddPointsRequest request, CancellationToken cancellationToken);
  /// <summary>Lưu vị trí/pin/mạng; nếu chuyến thuộc nhóm thì cập nhật vị trí lên nhóm và trả ảnh chụp nhóm (polling).</summary>
  Task<Result<HeartbeatResponse>> HeartbeatAsync(Guid userId, Guid tripId, HeartbeatRequest request, CancellationToken cancellationToken);
}
