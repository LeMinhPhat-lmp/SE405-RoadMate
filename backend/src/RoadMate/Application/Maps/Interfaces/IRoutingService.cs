using RoadMate.Application.Maps.DTOs.Requests;
using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Maps.Interfaces;

public interface IRoutingService
{
  /// <summary>Lộ trình origin → (waypoints) → destination; mỗi chặng 1 request Directions V2 rồi nối lại.</summary>
  Task<Result<DirectionsResponse>> DirectionsAsync(DirectionsRequest request, CancellationToken cancellationToken);
  /// <summary>Khoảng cách/thời gian giữa nhiều cặp điểm (Distance Matrix V2).</summary>
  Task<Result<DistanceMatrixResponse>> MatrixAsync(DistanceMatrixRequest request, CancellationToken cancellationToken);
}
