using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Social.Interfaces;

public interface ITripVisibilityService
{
  Task<Result<TripVisibilityResponse>> UpdateVisibilityAsync(
    Guid userId,
    Guid tripId,
    UpdateTripVisibilityRequest request,
    CancellationToken cancellationToken);
}
