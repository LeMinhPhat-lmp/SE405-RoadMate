using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Application.Tracking.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Tracking.Implements;

public class PublicTrackingService(IPublicTrackingReadModel publicTrackingReadModel, TimeProvider timeProvider) : IPublicTrackingService
{
  public const int RoutePointLimit = 2000;

  public async Task<Result<PublicTrackResponse>> GetAsync(string trackingToken, CancellationToken cancellationToken) =>
    await publicTrackingReadModel.GetAsync(trackingToken, timeProvider.GetUtcNow(), cancellationToken) ?? (Result<PublicTrackResponse>)Errors.LinkInvalid;

  public async Task<Result<PublicRouteResponse>> GetRouteAsync(string trackingToken, CancellationToken cancellationToken) =>
    await publicTrackingReadModel.GetRouteAsync(trackingToken, timeProvider.GetUtcNow(), RoutePointLimit, cancellationToken) ?? (Result<PublicRouteResponse>)Errors.LinkInvalid;
}
