using RoadMate.Application.Common;
using RoadMate.Application.Social;
using RoadMate.Application.Social.DTOs.Responses;

namespace RoadMate.Application.Abstractions.Persistence;

public sealed record PublicTripFeedQuery(
  string Sort,
  string? SearchText,
  string? Tag,
  double? MinDistanceKm,
  double? MaxDistanceKm,
  Guid? OwnerId,
  CursorPosition? RecentCursor,
  PopularTripCursor? PopularCursor,
  int Limit,
  double? NearLat = null,
  double? NearLng = null);

public interface ITripFeedReadModel
{
  Task<CursorPage<PublicTripCardDto>> ExplorePublicTripsAsync(Guid viewerUserId, PublicTripFeedQuery query, CancellationToken cancellationToken = default);
  Task<PublicTripDetailDto?> GetPublicTripDetailAsync(Guid tripId, Guid viewerUserId, CancellationToken cancellationToken = default);
  Task<CursorPage<PublicTripCardDto>> ListBookmarksPageAsync(Guid userId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
}
