using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Abstractions.Persistence;

/// <summary>Tracked lookups for administrative moderation across soft-deleted and non-owned aggregates.</summary>
public interface IAdminModerationRepository
{
  Task<Trip?> GetTripIncludingDeletedAsync(Guid tripId, CancellationToken cancellationToken = default);
  Task<Group?> GetGroupIncludingDeletedAsync(Guid groupId, CancellationToken cancellationToken = default);
  Task<TripComment?> GetCommentAsync(Guid commentId, CancellationToken cancellationToken = default);
  Task<Alert?> GetAlertAsync(Guid alertId, CancellationToken cancellationToken = default);
}
