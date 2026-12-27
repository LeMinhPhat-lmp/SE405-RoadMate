using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Common;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Application.Journal.Mappers;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;

namespace RoadMate.Application.Social.Implements;

public sealed class TripFeedService(
  ITripRepository tripRepository,
  IMemoryRepository memoryRepository,
  ITripAccessPolicy tripAccessPolicy,
  ITripFeedReadModel tripFeedReadModel,
  IMediaStorage mediaStorage) : ITripFeedService
{
  public const int MaxFeedLimit = 50;

  public async Task<Result<CursorPage<PublicTripCardDto>>> ExploreAsync(
    Guid viewerUserId,
    PublicTripFeedQueryRequest request,
    CancellationToken cancellationToken)
  {
    var sortMode = string.IsNullOrWhiteSpace(request.Sort) ? "recent" : request.Sort.Trim().ToLowerInvariant();
    if (sortMode is not ("recent" or "popular")) return TripSocialErrors.InvalidSort;

    CursorPosition? recentCursor = null;
    PopularTripCursor? popularCursor = null;
    if (sortMode == "recent")
    {
      if (!CursorPosition.TryDecode(request.Cursor, out recentCursor)) return CursorPagination.InvalidCursor;
    }
    else
    {
      if (!PopularTripCursor.TryDecode(request.Cursor, out popularCursor)) return CursorPagination.InvalidCursor;
    }

    if (request.MinKm is < 0 || request.MaxKm is < 0 || (request.MinKm.HasValue && request.MaxKm.HasValue && request.MinKm > request.MaxKm))
      return TripSocialErrors.InvalidDistanceRange;

    if ((request.NearLat.HasValue || request.NearLng.HasValue) &&
        !(request.NearLat is double lat && request.NearLng is double lng && Geo.ValidLatLng(lat, lng)))
      return Errors.InvalidLocation;

    var normalizedTag = string.IsNullOrWhiteSpace(request.Tag)
      ? null
      : request.Tag.Trim().Replace(",", string.Empty).ToLowerInvariant();
    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(request.Limit), MaxFeedLimit);

    var feedQuery = new PublicTripFeedQuery(
      sortMode,
      string.IsNullOrWhiteSpace(request.Q) ? null : request.Q.Trim(),
      string.IsNullOrEmpty(normalizedTag) ? null : normalizedTag,
      request.MinKm,
      request.MaxKm,
      request.OwnerId,
      recentCursor,
      popularCursor,
      normalizedLimit, request.NearLat, request.NearLng);

    return await tripFeedReadModel.ExplorePublicTripsAsync(viewerUserId, feedQuery, cancellationToken);
  }

  public async Task<Result<PublicTripDetailDto>> GetPublicDetailAsync(
    Guid viewerUserId,
    Guid tripId,
    CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null || !await tripAccessPolicy.CanViewAsync(viewerUserId, trip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    var tripDetail = await tripFeedReadModel.GetPublicTripDetailAsync(tripId, viewerUserId, cancellationToken);
    return tripDetail is null ? TripSocialErrors.TripNotVisible : tripDetail;
  }

  public async Task<Result<CursorPage<MemoryResponse>>> ListMemoriesAsync(
    Guid viewerUserId,
    Guid tripId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;

    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null || !await tripAccessPolicy.CanViewAsync(viewerUserId, trip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(limit), MaxFeedLimit);
    var memoryPage = await memoryRepository.ListByTripPageAsync(tripId, cursorPosition, normalizedLimit, cancellationToken);
    return new CursorPage<MemoryResponse>(
      memoryPage.Items.Select(memory => memory.ToDto(mediaStorage)).ToList(),
      memoryPage.NextCursor,
      memoryPage.HasMore);
  }

  public async Task<Result<CursorPage<PublicTripCardDto>>> ListBookmarksAsync(
    Guid userId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;
    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(limit), MaxFeedLimit);
    return await tripFeedReadModel.ListBookmarksPageAsync(userId, cursorPosition, normalizedLimit, cancellationToken);
  }
}
