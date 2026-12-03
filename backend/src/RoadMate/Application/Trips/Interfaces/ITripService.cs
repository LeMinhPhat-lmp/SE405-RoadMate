using RoadMate.Application.Shared;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Trips.Interfaces;

/// <summary>CRUD chuyến đi (bản nháp). Vòng đời chuyến (bắt đầu/kết thúc/nghỉ chân) nằm ở ITripLifecycleService.</summary>
public interface ITripService
{
  Task<Result<List<TripListItemResponse>>> ListAsync(Guid userId, string? status, CancellationToken cancellationToken);
  Task<Result<CursorPageResponse<TripListItemResponse>>> ListPageAsync(Guid userId, string? status, string? cursor, int? limit, CancellationToken cancellationToken);
  Task<Result<TripResponse>> GetAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<TripResponse>> CreateAsync(Guid userId, TripUpsertRequest request, CancellationToken cancellationToken);
  Task<Result<TripResponse>> UpdateAsync(Guid userId, Guid tripId, TripUpsertRequest request, CancellationToken cancellationToken);
  Task<Result> DeleteAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
}
