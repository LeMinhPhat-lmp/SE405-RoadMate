using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class AdminModerationRepository(AppDbContext dbContext) : IAdminModerationRepository
{
  public Task<Trip?> GetTripIncludingDeletedAsync(Guid tripId, CancellationToken cancellationToken = default) =>
    dbContext.Trips.IgnoreQueryFilters().FirstOrDefaultAsync(trip => trip.Id == tripId, cancellationToken);

  public Task<Group?> GetGroupIncludingDeletedAsync(Guid groupId, CancellationToken cancellationToken = default) =>
    dbContext.Groups.IgnoreQueryFilters().Include(group => group.Members).FirstOrDefaultAsync(group => group.Id == groupId, cancellationToken);

  public Task<TripComment?> GetCommentAsync(Guid commentId, CancellationToken cancellationToken = default) =>
    dbContext.TripComments.IgnoreQueryFilters().FirstOrDefaultAsync(comment => comment.Id == commentId, cancellationToken);

  public Task<Alert?> GetAlertAsync(Guid alertId, CancellationToken cancellationToken = default) =>
    dbContext.Alerts.FirstOrDefaultAsync(alert => alert.Id == alertId, cancellationToken);
}
