using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Common;
using RoadMate.Application.Social;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Mappers;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class TripFeedReadModel(
  AppDbContext dbContext,
  IMediaStorage mediaStorage,
  IFollowReadModel followReadModel) : ITripFeedReadModel
{
  public async Task<CursorPage<PublicTripCardDto>> ExplorePublicTripsAsync(
    Guid viewerUserId,
    PublicTripFeedQuery query,
    CancellationToken cancellationToken = default)
  {
    var limit = Math.Clamp(query.Limit, 1, 50);
    var tripQuery = BuildFeedQuery(query);

    List<Trip> pagedTrips;
    if (query.Sort == "popular")
    {
      if (query.PopularCursor is { } popularCursor)
      {
        var cursorLikes = popularCursor.LikeCount;
        var cursorPublishedAt = popularCursor.PublishedAt;
        var cursorId = popularCursor.Id;
        tripQuery = tripQuery.Where(trip =>
          trip.LikeCount < cursorLikes ||
          (trip.LikeCount == cursorLikes &&
            (trip.PublishedAt < cursorPublishedAt ||
              (trip.PublishedAt == cursorPublishedAt && trip.Id.CompareTo(cursorId) < 0))));
      }

      pagedTrips = await tripQuery
        .OrderByDescending(trip => trip.LikeCount)
        .ThenByDescending(trip => trip.PublishedAt)
        .ThenByDescending(trip => trip.Id)
        .Take(limit + 1)
        .ToListAsync(cancellationToken);

      return await BuildPopularCardPageAsync(viewerUserId, pagedTrips, limit, cancellationToken);
    }

    if (query.RecentCursor is { } recentCursor)
    {
      var cursorSortAt = recentCursor.SortAt;
      var cursorId = recentCursor.Id;
      tripQuery = tripQuery.Where(trip =>
        trip.PublishedAt < cursorSortAt ||
        (trip.PublishedAt == cursorSortAt && trip.Id.CompareTo(cursorId) < 0));
    }

    pagedTrips = await tripQuery
      .OrderByDescending(trip => trip.PublishedAt)
      .ThenByDescending(trip => trip.Id)
      .Take(limit + 1)
      .ToListAsync(cancellationToken);

    var recentPage = CursorPagination.ToPage(pagedTrips, limit, trip => new CursorPosition(trip.PublishedAt ?? trip.CreatedAt, trip.Id));
    var recentCards = await MapCardsAsync(viewerUserId, recentPage.Items, cancellationToken);
    return new CursorPage<PublicTripCardDto>(recentCards, recentPage.NextCursor, recentPage.HasMore);
  }

  public async Task<PublicTripDetailDto?> GetPublicTripDetailAsync(
    Guid tripId,
    Guid viewerUserId,
    CancellationToken cancellationToken = default)
  {
    var trip = await dbContext.Trips.AsNoTracking()
      .Include(candidate => candidate.Owner)
      .Include(candidate => candidate.Waypoints)
      .Include(candidate => candidate.Stats)
      .AsSplitQuery()
      .FirstOrDefaultAsync(candidate => candidate.Id == tripId, cancellationToken);

    if (trip is null) return null;

    var isLikedByMe = await dbContext.TripLikes.AsNoTracking()
      .AnyAsync(tripLike => tripLike.TripId == tripId && tripLike.UserId == viewerUserId, cancellationToken);
    var isBookmarkedByMe = await dbContext.TripBookmarks.AsNoTracking()
      .AnyAsync(tripBookmark => tripBookmark.TripId == tripId && tripBookmark.UserId == viewerUserId, cancellationToken);

    var coverMediaPath = trip.CoverMediaPath;
    if (string.IsNullOrWhiteSpace(coverMediaPath))
    {
      coverMediaPath = await dbContext.Memories.AsNoTracking()
        .Where(memory => memory.TripId == tripId && memory.Type == MemoryType.Photo && memory.MediaPath != null)
        .OrderBy(memory => memory.TakenAt)
        .ThenBy(memory => memory.Id)
        .Select(memory => memory.MediaPath)
        .FirstOrDefaultAsync(cancellationToken);
    }

    return trip.ToPublicTripDetail(ResolveSignedUrl(coverMediaPath), isLikedByMe, isBookmarkedByMe);
  }

  public async Task<CursorPage<PublicTripCardDto>> ListBookmarksPageAsync(
    Guid userId,
    CursorPosition? cursorPosition,
    int limit,
    CancellationToken cancellationToken = default)
  {
    var normalizedLimit = Math.Clamp(limit, 1, 50);
    var batchSize = Math.Max(normalizedLimit + 1, 25);
    var currentCursor = cursorPosition;
    var visibleItems = new List<(DateTimeOffset BookmarkedAt, Guid BookmarkId, Trip Trip)>(normalizedLimit + 1);

    const int maxScanIterations = 10;
    var scanIterations = 0;
    while (visibleItems.Count <= normalizedLimit && scanIterations++ < maxScanIterations)
    {
      var bookmarkQuery = dbContext.TripBookmarks.AsNoTracking()
        .Include(bookmark => bookmark.Trip)
        .ThenInclude(trip => trip!.Owner)
        .Where(bookmark =>
          bookmark.UserId == userId &&
          bookmark.Trip != null &&
          bookmark.Trip.DeletedAt == null &&
          bookmark.Trip.Status == TripStatus.Finished &&
          (bookmark.Trip.OwnerId == userId ||
            bookmark.Trip.Visibility == TripVisibility.Public ||
            bookmark.Trip.Visibility == TripVisibility.Followers));

      if (currentCursor is not null)
      {
        var cursorSortAt = currentCursor.SortAt;
        var cursorId = currentCursor.Id;
        bookmarkQuery = bookmarkQuery.Where(bookmark =>
          bookmark.CreatedAt < cursorSortAt ||
          (bookmark.CreatedAt == cursorSortAt && bookmark.Id.CompareTo(cursorId) < 0));
      }

      var candidateBatch = await bookmarkQuery
        .OrderByDescending(bookmark => bookmark.CreatedAt)
        .ThenByDescending(bookmark => bookmark.Id)
        .Take(batchSize)
        .ToListAsync(cancellationToken);

      if (candidateBatch.Count == 0) break;

      foreach (var bookmark in candidateBatch)
      {
        var bookmarkedTrip = bookmark.Trip!;
        if (bookmarkedTrip.OwnerId != userId &&
            bookmarkedTrip.Visibility == TripVisibility.Followers &&
            !await followReadModel.IsFollowingAsync(userId, bookmarkedTrip.OwnerId, cancellationToken))
        {
          continue;
        }

        visibleItems.Add((bookmark.CreatedAt, bookmark.Id, bookmarkedTrip));
        if (visibleItems.Count > normalizedLimit) break;
      }

      if (candidateBatch.Count < batchSize) break;
      var lastCandidate = candidateBatch[^1];
      currentCursor = new CursorPosition(lastCandidate.CreatedAt, lastCandidate.Id);
    }

    var pageSlice = CursorPagination.ToPage(visibleItems, normalizedLimit, entry => new CursorPosition(entry.BookmarkedAt, entry.BookmarkId));
    var cards = await MapCardsAsync(userId, pageSlice.Items.Select(entry => entry.Trip).ToList(), cancellationToken);
    return new CursorPage<PublicTripCardDto>(cards, pageSlice.NextCursor, pageSlice.HasMore);
  }

  private IQueryable<Trip> BuildFeedQuery(PublicTripFeedQuery query)
  {
    IQueryable<Trip> tripQuery = dbContext.Trips.AsNoTracking()
      .Include(trip => trip.Owner)
      .Where(trip =>
        trip.Visibility == TripVisibility.Public &&
        trip.Status == TripStatus.Finished &&
        trip.PublishedAt != null);

    if (!string.IsNullOrWhiteSpace(query.SearchText))
    {
      var escapedSearch = query.SearchText
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);
      var searchPattern = $"%{escapedSearch}%";
      tripQuery = tripQuery.Where(trip =>
        EF.Functions.ILike(trip.Title, searchPattern, "\\") ||
        (trip.ShareCaption != null && EF.Functions.ILike(trip.ShareCaption, searchPattern, "\\")) ||
        EF.Functions.ILike(trip.OriginName, searchPattern, "\\") ||
        EF.Functions.ILike(trip.DestName, searchPattern, "\\") ||
        (trip.TagsCsv != null && EF.Functions.ILike(trip.TagsCsv, searchPattern, "\\")));
    }

    if (!string.IsNullOrWhiteSpace(query.Tag))
    {
      var tokenPattern = $",{query.Tag},";
      tripQuery = tripQuery.Where(trip => trip.TagsCsv != null && ("," + trip.TagsCsv + ",").Contains(tokenPattern));
    }

    if (query.MinDistanceKm is { } minDistanceKm)
      tripQuery = tripQuery.Where(trip => trip.DistanceKm >= minDistanceKm);

    if (query.MaxDistanceKm is { } maxDistanceKm)
      tripQuery = tripQuery.Where(trip => trip.DistanceKm <= maxDistanceKm);

    if (query.OwnerId is { } ownerId)
      tripQuery = tripQuery.Where(trip => trip.OwnerId == ownerId);

    return tripQuery;
  }

  private async Task<CursorPage<PublicTripCardDto>> BuildPopularCardPageAsync(
    Guid viewerUserId,
    IReadOnlyList<Trip> fetchedTrips,
    int limit,
    CancellationToken cancellationToken)
  {
    var hasMore = fetchedTrips.Count > limit;
    var pageTrips = hasMore ? fetchedTrips.Take(limit).ToList() : fetchedTrips;
    var nextCursor = hasMore && pageTrips.Count > 0
      ? new PopularTripCursor(pageTrips[^1].LikeCount, pageTrips[^1].PublishedAt ?? pageTrips[^1].CreatedAt, pageTrips[^1].Id).Encode()
      : null;

    var cards = await MapCardsAsync(viewerUserId, pageTrips, cancellationToken);
    return new CursorPage<PublicTripCardDto>(cards, nextCursor, hasMore);
  }

  private async Task<IReadOnlyList<PublicTripCardDto>> MapCardsAsync(
    Guid viewerUserId,
    IReadOnlyList<Trip> trips,
    CancellationToken cancellationToken)
  {
    if (trips.Count == 0) return [];

    var tripIds = trips.Select(trip => trip.Id).ToList();
    var likedTripIds = (await dbContext.TripLikes.AsNoTracking()
      .Where(tripLike => tripLike.UserId == viewerUserId && tripIds.Contains(tripLike.TripId))
      .Select(tripLike => tripLike.TripId)
      .ToListAsync(cancellationToken))
      .ToHashSet();

    var bookmarkedTripIds = (await dbContext.TripBookmarks.AsNoTracking()
      .Where(tripBookmark => tripBookmark.UserId == viewerUserId && tripIds.Contains(tripBookmark.TripId))
      .Select(tripBookmark => tripBookmark.TripId)
      .ToListAsync(cancellationToken))
      .ToHashSet();

    var tripsNeedingFallbackCover = trips
      .Where(trip => string.IsNullOrWhiteSpace(trip.CoverMediaPath))
      .Select(trip => trip.Id)
      .ToList();

    var fallbackCoverPaths = new Dictionary<Guid, string>();
    if (tripsNeedingFallbackCover.Count > 0)
    {
      var photoMemories = await dbContext.Memories.AsNoTracking()
        .Where(memory => tripsNeedingFallbackCover.Contains(memory.TripId) && memory.Type == MemoryType.Photo && memory.MediaPath != null)
        .GroupBy(memory => memory.TripId)
        .Select(group => new
        {
          TripId = group.Key,
          MediaPath = group.OrderBy(memory => memory.TakenAt).ThenBy(memory => memory.Id).Select(memory => memory.MediaPath).FirstOrDefault()
        })
        .ToListAsync(cancellationToken);

      foreach (var photoMemory in photoMemories)
      {
        if (!string.IsNullOrEmpty(photoMemory.MediaPath))
        {
          fallbackCoverPaths[photoMemory.TripId] = photoMemory.MediaPath;
        }
      }
    }

    return trips.Select(trip =>
    {
      var coverMediaPath = trip.CoverMediaPath ?? fallbackCoverPaths.GetValueOrDefault(trip.Id);
      return trip.ToPublicTripCard(
        ResolveSignedUrl(coverMediaPath),
        likedTripIds.Contains(trip.Id),
        bookmarkedTripIds.Contains(trip.Id));
    }).ToList();
  }

  private string? ResolveSignedUrl(string? mediaPath)
  {
    if (string.IsNullOrWhiteSpace(mediaPath)) return null;
    var signedUrlResult = mediaStorage.CreateDownloadUrl(mediaPath);
    return signedUrlResult.IsSuccess ? signedUrlResult.Value.Url : null;
  }
}
