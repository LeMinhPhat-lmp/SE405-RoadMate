using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Social;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class TripCommentRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
  : SoftDeleteRepositoryBase<TripComment>(dbContext, currentUser, timeProvider), ITripCommentRepository
{
  public Task<TripComment?> GetByIdAndTripAsync(
    Guid commentId,
    Guid tripId,
    bool shouldTrackChanges = false,
    CancellationToken cancellationToken = default) =>
    Query(shouldTrackChanges)
      .Include(comment => comment.Author)
      .FirstOrDefaultAsync(comment => comment.Id == commentId && comment.TripId == tripId, cancellationToken);

  public async Task<CursorPage<TripComment>> ListPageByTripAsync(
    Guid tripId,
    Guid? parentCommentId,
    CursorPosition? cursorPosition,
    int limit,
    CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    IQueryable<TripComment> commentQuery = Set.AsNoTracking()
      .Include(comment => comment.Author)
      .Where(comment => comment.TripId == tripId && comment.ParentCommentId == parentCommentId);

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      commentQuery = commentQuery.Where(comment =>
        comment.CreatedAt < cursorSortAt ||
        (comment.CreatedAt == cursorSortAt && comment.Id.CompareTo(cursorId) < 0));
    }

    var comments = await commentQuery
      .OrderByDescending(comment => comment.CreatedAt)
      .ThenByDescending(comment => comment.Id)
      .Take(normalizedLimit + 1)
      .ToListAsync(cancellationToken);

    return CursorPagination.ToPage(comments, normalizedLimit, comment => new CursorPosition(comment.CreatedAt, comment.Id));
  }

  public async Task<bool> SoftDeleteIfActiveAsync(
    Guid commentId,
    Guid tripId,
    Guid deletedBy,
    DateTimeOffset deletedAt,
    CancellationToken cancellationToken = default)
  {
    var affectedRows = await Set
      .IgnoreQueryFilters()
      .Where(comment => comment.Id == commentId && comment.TripId == tripId && comment.DeletedAt == null)
      .ExecuteUpdateAsync(
        setters => setters
          .SetProperty(comment => comment.DeletedAt, deletedAt)
          .SetProperty(comment => comment.DeletedBy, deletedBy)
          .SetProperty(comment => comment.UpdatedAt, deletedAt)
          .SetProperty(comment => comment.UpdatedBy, deletedBy),
        cancellationToken);
    return affectedRows > 0;
  }
}
