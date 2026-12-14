using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.DTOs.Responses;
using RoadMate.Application.Alerts.Mappers;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class AlertReadModel(AppDbContext dbContext) : IAlertReadModel
{
  public async Task<AlertResponse?> GetByIdAsync(Guid alertId, CancellationToken cancellationToken = default)
  {
    var alert = await dbContext.Alerts.AsNoTracking()
      .Include(existingAlert => existingAlert.Deliveries)
      .Include(existingAlert => existingAlert.Acks)
      .AsSplitQuery()
      .FirstOrDefaultAsync(existingAlert => existingAlert.Id == alertId, cancellationToken);
    return alert?.ToDto(alert.Deliveries.OrderBy(delivery => delivery.CreatedAt), alert.Acks);
  }

  public async Task<IReadOnlyList<AlertResponse>> ListForTripAsync(Guid tripId, CancellationToken cancellationToken = default)
  {
    var alerts = await dbContext.Alerts.AsNoTracking().Include(alert => alert.Deliveries).Include(alert => alert.Acks).AsSplitQuery()
      .Where(alert => alert.TripId == tripId).OrderByDescending(alert => alert.CreatedAt).ThenByDescending(alert => alert.Id).ToListAsync(cancellationToken);
    return alerts.Select(alert => alert.ToDto(alert.Deliveries.OrderBy(delivery => delivery.CreatedAt), alert.Acks)).ToList();
  }

  public async Task<CursorPage<AlertResponse>> ListForTripPageAsync(Guid tripId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    IQueryable<Alert> alertQuery = dbContext.Alerts.AsNoTracking()
      .Include(alert => alert.Deliveries).Include(alert => alert.Acks).AsSplitQuery()
      .Where(alert => alert.TripId == tripId);

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      alertQuery = alertQuery.Where(alert => alert.CreatedAt < cursorSortAt || (alert.CreatedAt == cursorSortAt && alert.Id.CompareTo(cursorId) < 0));
    }

    var alerts = await alertQuery.OrderByDescending(alert => alert.CreatedAt).ThenByDescending(alert => alert.Id).Take(normalizedLimit + 1).ToListAsync(cancellationToken);
    var alertPage = CursorPagination.ToPage(alerts, normalizedLimit, alert => new CursorPosition(alert.CreatedAt, alert.Id));
    var alertResponses = alertPage.Items.Select(alert => alert.ToDto(alert.Deliveries.OrderBy(delivery => delivery.CreatedAt), alert.Acks)).ToList();
    return new CursorPage<AlertResponse>(alertResponses, alertPage.NextCursor, alertPage.HasMore);
  }
}
