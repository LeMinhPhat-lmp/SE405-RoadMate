using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Social.Interfaces;

public interface ITripCloneService
{
  Task<Result<TripResponse>> CloneAsync(
    Guid userId,
    Guid sourceTripId,
    CloneTripRequest? request,
    CancellationToken cancellationToken);
}
