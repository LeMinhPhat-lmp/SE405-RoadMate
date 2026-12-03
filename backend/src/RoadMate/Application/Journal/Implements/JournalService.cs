using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Application.Journal.Mappers;
using RoadMate.Application.Trips;
using RoadMate.Application.Trips.Mappers;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Journal.Implements;

public class JournalService(ITripRepository tripRepository, IMemoryRepository memoryRepository, IMediaStorage mediaStorage) : IJournalService
{
  public async Task<Result<JournalResponse>> GetJournalAsync(Guid userId, Guid tripId, int timezoneOffsetHours, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    var tripMemories = await memoryRepository.ListByTripAsync(tripId, cancellationToken);
    var journalDays = tripMemories.GroupBy(memory => DateOnly.FromDateTime(memory.TakenAt.UtcDateTime.AddHours(timezoneOffsetHours)))
      .OrderBy(dayGroup => dayGroup.Key)
      .Select(dayGroup => new JournalDayResponse(dayGroup.Key, dayGroup.OrderBy(memory => memory.TakenAt).Select(memory => memory.ToDto(mediaStorage)).ToList())).ToList();
    return new JournalResponse(trip.Id, trip.Title, EnumWire.ToWire(trip.Status), trip.Stats?.ToDto(),
      trip.Waypoints.OrderBy(waypoint => waypoint.Seq).Select(waypoint => waypoint.ToDto()).ToList(), journalDays);
  }
}
