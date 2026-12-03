using RoadMate.Application.Alerts;
using RoadMate.Application.Tracking;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IPublicTrackingReadModel
{
  /// <summary>Null when the token is unknown or expired at <paramref name="currentTime"/>.</summary>
  Task<PublicTrackResponse?> GetAsync(string trackingToken, DateTimeOffset currentTime, CancellationToken cancellationToken = default);
  Task<PublicRouteResponse?> GetRouteAsync(string trackingToken, DateTimeOffset currentTime, int maximumPoints, CancellationToken cancellationToken = default);
}
