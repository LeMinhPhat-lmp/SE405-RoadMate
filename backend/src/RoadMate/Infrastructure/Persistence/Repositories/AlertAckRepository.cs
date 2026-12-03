using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class AlertAckRepository(AppDbContext dbContext) : RepositoryBase<AlertAck>(dbContext), IAlertAckRepository
{
  public async Task<IReadOnlyList<AlertAck>> ListByAlertAsync(Guid alertId, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(alertAck => alertAck.AlertId == alertId).ToListAsync(cancellationToken);

  public Task<AlertAck?> GetByTokenAsync(string token, CancellationToken cancellationToken = default) =>
    Set.Include(alertAck => alertAck.Alert).ThenInclude(alert => alert!.User).FirstOrDefaultAsync(alertAck => alertAck.Token == token, cancellationToken);
}
