using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class UserProfileReadModel(AppDbContext dbContext) : IUserProfileReadModel
{
  public Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default) =>
    dbContext.Users.AsNoTracking().AnyAsync(user => user.Id == userId, cancellationToken);

  public async Task<UserProfileResponse?> GetPublicProfileAsync(
    Guid viewerUserId,
    Guid targetUserId,
    CancellationToken cancellationToken = default)
  {
    var user = await dbContext.Users.AsNoTracking()
      .Where(candidate => candidate.Id == targetUserId)
      .Select(candidate => new
      {
        candidate.Id,
        candidate.Name,
        candidate.AvatarUrl,
        candidate.VehicleType,
        candidate.CreatedAt
      })
      .FirstOrDefaultAsync(cancellationToken);

    if (user is null) return null;

    var aggregatedStats = await dbContext.Trips.AsNoTracking()
      .Where(trip =>
        trip.OwnerId == targetUserId &&
        trip.Visibility == TripVisibility.Public &&
        trip.Status == TripStatus.Finished &&
        trip.PublishedAt != null)
      .GroupBy(_ => 1)
      .Select(group => new
      {
        PublicTripCount = group.Count(),
        TotalPublicDistanceKm = group.Sum(trip => trip.DistanceKm),
        TotalLikesReceived = group.Sum(trip => trip.LikeCount),
        TotalClonesReceived = group.Sum(trip => trip.CloneCount)
      })
      .FirstOrDefaultAsync(cancellationToken);

    var stats = aggregatedStats is null
      ? new UserProfileStatsDto(0, 0, 0, 0)
      : new UserProfileStatsDto(
          aggregatedStats.PublicTripCount,
          Math.Round(aggregatedStats.TotalPublicDistanceKm, 2),
          aggregatedStats.TotalLikesReceived,
          aggregatedStats.TotalClonesReceived);

    return new UserProfileResponse(
      user.Id,
      user.Name,
      user.AvatarUrl,
      user.VehicleType,
      user.CreatedAt,
      stats,
      viewerUserId == targetUserId);
  }
}
