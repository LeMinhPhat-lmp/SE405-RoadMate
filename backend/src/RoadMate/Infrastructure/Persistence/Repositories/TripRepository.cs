using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class TripRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider) : SoftDeleteRepositoryBase<Trip>(dbContext, currentUser, timeProvider), ITripRepository
{
  public Task<Trip?> GetOwnedAsync(Guid tripId, Guid ownerId, CancellationToken cancellationToken = default) =>
    Set.FirstOrDefaultAsync(trip => trip.Id == tripId && trip.OwnerId == ownerId, cancellationToken);

  public Task<Trip?> GetOwnedWithDetailsAsync(Guid tripId, Guid ownerId, CancellationToken cancellationToken = default) =>
    Set.Include(trip => trip.Waypoints).Include(trip => trip.Recipients).Include(trip => trip.Live).Include(trip => trip.Stats).AsSplitQuery()
      .FirstOrDefaultAsync(trip => trip.Id == tripId && trip.OwnerId == ownerId, cancellationToken);

  public async Task<IReadOnlyList<Trip>> ListByOwnerAsync(Guid ownerId, TripStatus? tripStatus, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Include(trip => trip.Waypoints).Include(trip => trip.Recipients).AsSplitQuery()
      .Where(trip => trip.OwnerId == ownerId && (tripStatus == null || trip.Status == tripStatus))
      .OrderByDescending(trip => trip.CreatedAt).ThenByDescending(trip => trip.Id).ToListAsync(cancellationToken);

  public async Task<CursorPage<Trip>> ListByOwnerPageAsync(Guid ownerId, TripStatus? tripStatus, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    IQueryable<Trip> tripQuery = Set.AsNoTracking()
      .Include(trip => trip.Waypoints).Include(trip => trip.Recipients).AsSplitQuery()
      .Where(trip => trip.OwnerId == ownerId && (tripStatus == null || trip.Status == tripStatus));

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      tripQuery = tripQuery.Where(trip => trip.CreatedAt < cursorSortAt || (trip.CreatedAt == cursorSortAt && trip.Id.CompareTo(cursorId) < 0));
    }

    var trips = await tripQuery.OrderByDescending(trip => trip.CreatedAt).ThenByDescending(trip => trip.Id).Take(normalizedLimit + 1).ToListAsync(cancellationToken);
    return CursorPagination.ToPage(trips, normalizedLimit, trip => new CursorPosition(trip.CreatedAt, trip.Id));
  }

  public Task<bool> HasActiveAsync(Guid ownerId, CancellationToken cancellationToken = default) => Set.AnyAsync(trip => trip.OwnerId == ownerId && trip.Status == TripStatus.Active, cancellationToken);

  public async Task<IReadOnlyList<Trip>> ListActiveForMonitoringAsync(CancellationToken cancellationToken = default) =>
    await Set.Include(trip => trip.Live).Include(trip => trip.Waypoints).Include(trip => trip.Owner).AsSplitQuery().Where(trip => trip.Status == TripStatus.Active).ToListAsync(cancellationToken);

  public async Task<IReadOnlyList<Trip>> ListInGroupAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default) =>
    await Set.Where(trip => trip.OwnerId == userId && trip.GroupId == groupId).ToListAsync(cancellationToken);
}
