using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Social;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Mappers;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Tests.TestKit;

public sealed partial class World
{
  private sealed partial class FakeTrips
  {
    public Task<Trip?> GetByIdWithDetailsAsync(Guid tripId, CancellationToken ct = default) =>
      Task.FromResult(Active.FirstOrDefault(trip => trip.Id == tripId));

    public Task AdjustLikeCountAsync(Guid tripId, int delta, CancellationToken ct = default) =>
      AdjustTripCounterAsync(tripId, nameof(Trip.LikeCount), delta);

    public Task AdjustBookmarkCountAsync(Guid tripId, int delta, CancellationToken ct = default) =>
      AdjustTripCounterAsync(tripId, nameof(Trip.BookmarkCount), delta);

    public Task AdjustCommentCountAsync(Guid tripId, int delta, CancellationToken ct = default) =>
      AdjustTripCounterAsync(tripId, nameof(Trip.CommentCount), delta);

    public Task IncrementCloneCountAsync(Guid tripId, CancellationToken ct = default) =>
      AdjustTripCounterAsync(tripId, nameof(Trip.CloneCount), 1);

    private Task AdjustTripCounterAsync(Guid tripId, string propertyName, int delta)
    {
      var trip = Active.FirstOrDefault(candidate => candidate.Id == tripId);
      if (trip is not null)
      {
        var property = typeof(Trip).GetProperty(propertyName)!;
        var currentValue = (int)property.GetValue(trip)!;
        property.SetValue(trip, Math.Max(0, currentValue + delta));
      }
      return Task.CompletedTask;
    }
  }

  private sealed class FakeTripLikes(World w) : ITripLikeRepository
  {
    public Task<TripLike?> GetByIdAsync(Guid id, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(w.TripLikes.FirstOrDefault(like => like.Id == id));
    public Task<List<TripLike>> ListEntitiesAsync(int? skip, int? take, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Slice(w.TripLikes, skip, take));
    public Task AddAsync(TripLike entity, CancellationToken ct = default) { w.TripLikes.Add(entity); return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<TripLike> entities, CancellationToken ct = default) { w.TripLikes.AddRange(entities); return Task.CompletedTask; }
    public void Update(TripLike entity) { }
    public void Remove(TripLike entity) => w.TripLikes.Remove(entity);
    public void RemoveRange(IEnumerable<TripLike> entities) { foreach (var entity in entities.ToList()) w.TripLikes.Remove(entity); }

    public Task<bool> InsertIgnoreDuplicateAsync(TripLike tripLike, CancellationToken ct = default)
    {
      if (w.TripLikes.Any(existing => existing.TripId == tripLike.TripId && existing.UserId == tripLike.UserId))
      {
        return Task.FromResult(false);
      }
      w.TripLikes.Add(tripLike);
      return Task.FromResult(true);
    }

    public Task<bool> DeleteIfExistsAsync(Guid tripId, Guid userId, CancellationToken ct = default)
    {
      var removedCount = w.TripLikes.RemoveAll(like => like.TripId == tripId && like.UserId == userId);
      return Task.FromResult(removedCount > 0);
    }

    public Task<bool> ExistsAsync(Guid tripId, Guid userId, CancellationToken ct = default) =>
      Task.FromResult(w.TripLikes.Any(like => like.TripId == tripId && like.UserId == userId));
  }

  private sealed class FakeTripBookmarks(World w) : ITripBookmarkRepository
  {
    public Task<TripBookmark?> GetByIdAsync(Guid id, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(w.TripBookmarks.FirstOrDefault(bookmark => bookmark.Id == id));
    public Task<List<TripBookmark>> ListEntitiesAsync(int? skip, int? take, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Slice(w.TripBookmarks, skip, take));
    public Task AddAsync(TripBookmark entity, CancellationToken ct = default) { w.TripBookmarks.Add(entity); return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<TripBookmark> entities, CancellationToken ct = default) { w.TripBookmarks.AddRange(entities); return Task.CompletedTask; }
    public void Update(TripBookmark entity) { }
    public void Remove(TripBookmark entity) => w.TripBookmarks.Remove(entity);
    public void RemoveRange(IEnumerable<TripBookmark> entities) { foreach (var entity in entities.ToList()) w.TripBookmarks.Remove(entity); }

    public Task<bool> InsertIgnoreDuplicateAsync(TripBookmark tripBookmark, CancellationToken ct = default)
    {
      if (w.TripBookmarks.Any(existing => existing.TripId == tripBookmark.TripId && existing.UserId == tripBookmark.UserId))
      {
        return Task.FromResult(false);
      }
      w.TripBookmarks.Add(tripBookmark);
      return Task.FromResult(true);
    }

    public Task<bool> DeleteIfExistsAsync(Guid tripId, Guid userId, CancellationToken ct = default)
    {
      var removedCount = w.TripBookmarks.RemoveAll(bookmark => bookmark.TripId == tripId && bookmark.UserId == userId);
      return Task.FromResult(removedCount > 0);
    }

    public Task<bool> ExistsAsync(Guid tripId, Guid userId, CancellationToken ct = default) =>
      Task.FromResult(w.TripBookmarks.Any(bookmark => bookmark.TripId == tripId && bookmark.UserId == userId));
  }

  private sealed class FakeTripComments(World w) : ITripCommentRepository
  {
    private IEnumerable<TripComment> Active => w.TripComments.Where(comment => !comment.IsDeleted);

    public Task<TripComment?> GetByIdAsync(Guid id, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Active.FirstOrDefault(comment => comment.Id == id));

    public Task<List<TripComment>> ListEntitiesAsync(int? skip, int? take, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Slice(Active, skip, take));

    public Task AddAsync(TripComment entity, CancellationToken ct = default)
    {
      if (entity.CreatedAt == default)
      {
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(entity, w.Clock.Now);
      }
      w.TripComments.Add(entity);
      return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<TripComment> entities, CancellationToken ct = default)
    {
      foreach (var entity in entities)
      {
        if (entity.CreatedAt == default)
        {
          typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(entity, w.Clock.Now);
        }
        w.TripComments.Add(entity);
      }
      return Task.CompletedTask;
    }

    public void Update(TripComment entity)
    {
      if (entity.UpdatedAt is null || entity.UpdatedAt == default) entity.Touch(w.Clock.Now);
    }

    public void Remove(TripComment entity) => w.TripComments.Remove(entity);
    public void RemoveRange(IEnumerable<TripComment> entities) { foreach (var entity in entities.ToList()) w.TripComments.Remove(entity); }

    public void Delete(TripComment entity)
    {
      entity.SoftDelete(Guid.Empty, w.Clock.Now);
      entity.Touch(w.Clock.Now);
    }

    public void DeleteRange(IEnumerable<TripComment> entities)
    {
      foreach (var entity in entities) Delete(entity);
    }

    public Task<TripComment?> GetByIdAndTripAsync(Guid commentId, Guid tripId, bool shouldTrackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(HydrateAuthor(Active.FirstOrDefault(comment => comment.Id == commentId && comment.TripId == tripId)));

    public Task<CursorPage<TripComment>> ListPageByTripAsync(Guid tripId, Guid? parentCommentId, CursorPosition? cursorPosition, int limit, CancellationToken ct = default)
    {
      var normalizedLimit = CursorPagination.NormalizeLimit(limit);
      var query = Active.Where(comment => comment.TripId == tripId && comment.ParentCommentId == parentCommentId);
      if (cursorPosition is not null)
      {
        query = query.Where(comment =>
          comment.CreatedAt < cursorPosition.SortAt ||
          (comment.CreatedAt == cursorPosition.SortAt && comment.Id.CompareTo(cursorPosition.Id) < 0));
      }

      var rows = query
        .OrderByDescending(comment => comment.CreatedAt)
        .ThenByDescending(comment => comment.Id)
        .Take(normalizedLimit + 1)
        .Select(comment => HydrateAuthor(comment)!)
        .ToList();

      return Task.FromResult(CursorPagination.ToPage(rows, normalizedLimit, comment => new CursorPosition(comment.CreatedAt, comment.Id)));
    }

    public Task<int> SoftDeleteIfActiveAsync(
      Guid commentId,
      Guid tripId,
      Guid deletedBy,
      DateTimeOffset deletedAt,
      CancellationToken ct = default)
    {
      var comment = Active.FirstOrDefault(candidate => candidate.Id == commentId && candidate.TripId == tripId);
      if (comment is null) return Task.FromResult(0);

      comment.SoftDelete(deletedBy, deletedAt);
      comment.Touch(deletedAt);
      var deletedCount = 1;

      foreach (var reply in Active.Where(candidate => candidate.ParentCommentId == commentId && candidate.TripId == tripId).ToList())
      {
        reply.SoftDelete(deletedBy, deletedAt);
        reply.Touch(deletedAt);
        deletedCount++;
      }

      return Task.FromResult(deletedCount);
    }

    private TripComment? HydrateAuthor(TripComment? comment)
    {
      if (comment is null) return null;
      typeof(TripComment).GetProperty(nameof(TripComment.Author))!.SetValue(comment, w.Users.FirstOrDefault(user => user.Id == comment.AuthorId));
      return comment;
    }
  }

  private sealed class FakeFollowRead : IFollowReadModel
  {
    public Task<bool> IsFollowingAsync(Guid followerUserId, Guid followeeUserId, CancellationToken ct = default) =>
      Task.FromResult(false);
  }

  private sealed class FakeTripFeedRead(World w) : ITripFeedReadModel
  {
    public Task<CursorPage<PublicTripCardDto>> ExplorePublicTripsAsync(Guid viewerUserId, PublicTripFeedQuery query, CancellationToken ct = default)
    {
      IEnumerable<Trip> tripQuery = w.Trips.Where(trip =>
        !trip.IsDeleted &&
        trip.Visibility == TripVisibility.Public &&
        trip.Status == TripStatus.Finished &&
        trip.PublishedAt != null);

      if (!string.IsNullOrWhiteSpace(query.SearchText))
      {
        var term = query.SearchText;
        tripQuery = tripQuery.Where(trip =>
          trip.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
          (trip.ShareCaption?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
          trip.OriginName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
          trip.DestName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
          (trip.TagsCsv?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
      }

      if (!string.IsNullOrWhiteSpace(query.Tag))
      {
        var token = $",{query.Tag},";
        tripQuery = tripQuery.Where(trip => trip.TagsCsv is not null && ($",{trip.TagsCsv},").Contains(token, StringComparison.Ordinal));
      }

      if (query.MinDistanceKm is { } minDistanceKm) tripQuery = tripQuery.Where(trip => trip.DistanceKm >= minDistanceKm);
      if (query.MaxDistanceKm is { } maxDistanceKm) tripQuery = tripQuery.Where(trip => trip.DistanceKm <= maxDistanceKm);
      if (query.OwnerId is { } ownerId) tripQuery = tripQuery.Where(trip => trip.OwnerId == ownerId);

      var limit = Math.Clamp(query.Limit, 1, 50);

      if (query.Sort == "popular")
      {
        if (query.PopularCursor is { } popularCursor)
        {
          tripQuery = tripQuery.Where(trip =>
            trip.LikeCount < popularCursor.LikeCount ||
            (trip.LikeCount == popularCursor.LikeCount &&
              (trip.PublishedAt!.Value < popularCursor.PublishedAt ||
                (trip.PublishedAt!.Value == popularCursor.PublishedAt && trip.Id.CompareTo(popularCursor.Id) < 0))));
        }

        var popularRows = tripQuery
          .OrderByDescending(trip => trip.LikeCount)
          .ThenByDescending(trip => trip.PublishedAt)
          .ThenByDescending(trip => trip.Id)
          .Take(limit + 1)
          .ToList();

        var hasMorePopular = popularRows.Count > limit;
        var popularItems = hasMorePopular ? popularRows.Take(limit).ToList() : popularRows;
        var nextPopularCursor = hasMorePopular && popularItems.Count > 0
          ? new PopularTripCursor(popularItems[^1].LikeCount, popularItems[^1].PublishedAt ?? popularItems[^1].CreatedAt, popularItems[^1].Id).Encode()
          : null;

        return Task.FromResult(new CursorPage<PublicTripCardDto>(
          popularItems.Select(trip => MapCard(viewerUserId, trip)).ToList(),
          nextPopularCursor,
          hasMorePopular));
      }

      if (query.RecentCursor is { } recentCursor)
      {
        tripQuery = tripQuery.Where(trip =>
          trip.PublishedAt!.Value < recentCursor.SortAt ||
          (trip.PublishedAt!.Value == recentCursor.SortAt && trip.Id.CompareTo(recentCursor.Id) < 0));
      }

      var recentRows = tripQuery
        .OrderByDescending(trip => trip.PublishedAt)
        .ThenByDescending(trip => trip.Id)
        .Take(limit + 1)
        .ToList();

      var recentPage = CursorPagination.ToPage(recentRows, limit, trip => new CursorPosition(trip.PublishedAt ?? trip.CreatedAt, trip.Id));
      return Task.FromResult(new CursorPage<PublicTripCardDto>(
        recentPage.Items.Select(trip => MapCard(viewerUserId, trip)).ToList(),
        recentPage.NextCursor,
        recentPage.HasMore));
    }

    public Task<PublicTripDetailDto?> GetPublicTripDetailAsync(Guid tripId, Guid viewerUserId, CancellationToken ct = default)
    {
      var trip = w.Trips.FirstOrDefault(candidate => !candidate.IsDeleted && candidate.Id == tripId);
      if (trip is null) return Task.FromResult<PublicTripDetailDto?>(null);

      HydrateOwner(trip);
      var isLikedByMe = w.TripLikes.Any(like => like.TripId == tripId && like.UserId == viewerUserId);
      var isBookmarkedByMe = w.TripBookmarks.Any(bookmark => bookmark.TripId == tripId && bookmark.UserId == viewerUserId);
      return Task.FromResult<PublicTripDetailDto?>(trip.ToPublicTripDetail(ResolveCoverUrl(trip), isLikedByMe, isBookmarkedByMe));
    }

    public Task<CursorPage<PublicTripCardDto>> ListBookmarksPageAsync(Guid userId, CursorPosition? cursorPosition, int limit, CancellationToken ct = default)
    {
      var normalizedLimit = Math.Clamp(limit, 1, 50);
      var query = w.TripBookmarks
        .Where(bookmark => bookmark.UserId == userId)
        .Select(bookmark => new
        {
          Bookmark = bookmark,
          Trip = w.Trips.FirstOrDefault(trip => !trip.IsDeleted && trip.Id == bookmark.TripId)
        })
        .Where(entry =>
          entry.Trip != null &&
          entry.Trip.Status == TripStatus.Finished &&
          (entry.Trip.OwnerId == userId || entry.Trip.Visibility == TripVisibility.Public));

      if (cursorPosition is not null)
      {
        query = query.Where(entry =>
          entry.Bookmark.CreatedAt < cursorPosition.SortAt ||
          (entry.Bookmark.CreatedAt == cursorPosition.SortAt && entry.Bookmark.Id.CompareTo(cursorPosition.Id) < 0));
      }

      var rows = query
        .OrderByDescending(entry => entry.Bookmark.CreatedAt)
        .ThenByDescending(entry => entry.Bookmark.Id)
        .Take(normalizedLimit + 1)
        .ToList();

      var page = CursorPagination.ToPage(rows, normalizedLimit, entry => new CursorPosition(entry.Bookmark.CreatedAt, entry.Bookmark.Id));
      return Task.FromResult(new CursorPage<PublicTripCardDto>(
        page.Items.Select(entry => MapCard(userId, entry.Trip!)).ToList(),
        page.NextCursor,
        page.HasMore));
    }

    private PublicTripCardDto MapCard(Guid viewerUserId, Trip trip)
    {
      HydrateOwner(trip);
      var isLikedByMe = w.TripLikes.Any(like => like.TripId == trip.Id && like.UserId == viewerUserId);
      var isBookmarkedByMe = w.TripBookmarks.Any(bookmark => bookmark.TripId == trip.Id && bookmark.UserId == viewerUserId);
      return trip.ToPublicTripCard(ResolveCoverUrl(trip), isLikedByMe, isBookmarkedByMe);
    }

    private void HydrateOwner(Trip trip) =>
      typeof(Trip).GetProperty(nameof(Trip.Owner))!.SetValue(trip, w.Users.FirstOrDefault(user => user.Id == trip.OwnerId));

    private string? ResolveCoverUrl(Trip trip)
    {
      var coverPath = trip.CoverMediaPath;
      if (string.IsNullOrWhiteSpace(coverPath))
      {
        coverPath = w.Memories
          .Where(memory => !memory.IsDeleted && memory.TripId == trip.Id && memory.Type == MemoryType.Photo && memory.MediaPath != null)
          .OrderBy(memory => memory.TakenAt)
          .ThenBy(memory => memory.Id)
          .Select(memory => memory.MediaPath)
          .FirstOrDefault();
      }
      if (string.IsNullOrWhiteSpace(coverPath)) return null;
      var signed = w.Storage.CreateDownloadUrl(coverPath);
      return signed.IsSuccess ? signed.Value.Url : null;
    }
  }
}
