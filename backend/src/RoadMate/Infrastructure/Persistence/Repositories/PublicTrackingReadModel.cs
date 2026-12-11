using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Shared;
using RoadMate.Application.Tracking;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Infrastructure.Persistence.Repositories;

/// <summary>Anonymous relatives' page: only an ABBREVIATED owner name, never ids or contact data.</summary>
public class PublicTrackingReadModel(AppDbContext dbContext) : IPublicTrackingReadModel
{
  public async Task<PublicTrackResponse?> GetAsync(string trackingToken, DateTimeOffset currentTime, CancellationToken cancellationToken = default)
  {
    var trip = await ActiveByToken(trackingToken, currentTime).Include(existingTrip => existingTrip.Owner).Include(existingTrip => existingTrip.Live).AsSplitQuery().FirstOrDefaultAsync(cancellationToken);
    if (trip is null) return null;
    var openAlerts = await dbContext.Alerts.AsNoTracking().Where(alert => alert.TripId == trip.Id && (alert.Status == AlertStatus.Pending || alert.Status == AlertStatus.Sent))
      .OrderByDescending(alert => alert.CreatedAt).ToListAsync(cancellationToken);
    var liveResponse = trip.Live is null ? null : new PublicLiveResponse(trip.Live.Lat, trip.Live.Lng, trip.Live.Speed, trip.Live.Battery, trip.Live.NetworkOk, trip.Live.UpdatedAt.UtcDateTime);
    return new PublicTrackResponse(NameFormatter.Abbreviate(trip.Owner?.Name), trip.Title, EnumWire.ToWire(trip.Status),
      new LocationResponse(trip.DestName, trip.DestLat, trip.DestLng), liveResponse,
      openAlerts.Select(alert => new PublicAlertResponse(EnumWire.ToWire(alert.Type), EnumWire.ToWire(alert.Status), alert.Lat, alert.Lng, alert.CreatedAt)).ToList());
  }

  public async Task<PublicRouteResponse?> GetRouteAsync(string trackingToken, DateTimeOffset currentTime, int maximumPoints, CancellationToken cancellationToken = default)
  {
    var tripHeader = await ActiveByToken(trackingToken, currentTime)
      .Select(trip => new { trip.Id, trip.PlannedPolyline })
      .FirstOrDefaultAsync(cancellationToken);
    if (tripHeader is null) return null;
    var routePoints = (await dbContext.TripPoints.AsNoTracking()
        .Where(tripPoint => tripPoint.TripId == tripHeader.Id)
        .OrderByDescending(tripPoint => tripPoint.RecordedAt)
        .Take(maximumPoints)
        .Select(tripPoint => new { tripPoint.Lat, tripPoint.Lng })
        .ToListAsync(cancellationToken))
      .AsEnumerable()
      .Reverse()
      .Select(tripPoint => new LatLng(tripPoint.Lat, tripPoint.Lng))
      .ToList();
    return new PublicRouteResponse(tripHeader.PlannedPolyline, routePoints);
  }

  /// <summary>Token must exist and (if the trip ended) not be expired.</summary>
  private IQueryable<Trip> ActiveByToken(string trackingToken, DateTimeOffset currentTime) =>
    dbContext.Trips.AsNoTracking().Where(trip => trip.TrackingToken == trackingToken && (trip.TrackingExpiresAt == null || trip.TrackingExpiresAt > currentTime));
}
