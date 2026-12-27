using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Shared;
using RoadMate.Application.Tracking;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Application.Trips.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips.Implements;

public class TripService(ITripRepository tripRepository, IEmergencyContactRepository emergencyContactRepository, IUnitOfWork unitOfWork, IOptions<TrackingOptions> trackingOptions,
  IMemoryRepository memories, IMediaStorage storage) : ITripService
{
  public async Task<Result<List<TripListItemResponse>>> ListAsync(Guid userId, string? status, CancellationToken cancellationToken)
  {
    TripStatus? statusFilter = null;
    if (status is not null && EnumWire.TryParse<TripStatus>(status, out var parsedStatus)) statusFilter = parsedStatus;
    else if (status is not null) return new List<TripListItemResponse>();       // unknown status: legacy returned an empty list
    var trips = await tripRepository.ListByOwnerAsync(userId, statusFilter, cancellationToken);
    var covers = await memories.ListCoverPathsAsync(trips.Where(t => t.Status == TripStatus.Finished && t.CoverMediaPath == null)
      .Select(t => t.Id).ToList(), cancellationToken);
    return trips.Select(trip =>
    {
      var path = trip.CoverMediaPath ?? covers.GetValueOrDefault(trip.Id)?.FirstOrDefault();
      var url = path != null && storage.CreateDownloadUrl(path) is { IsSuccess: true } signed ? signed.Value.Url : null;
      return trip.ToListItem() with { CoverMediaUrl = url, Visibility = EnumWire.ToWire(trip.Visibility) };
    }).ToList();
  }

  public async Task<Result<CursorPageResponse<TripListItemResponse>>> ListPageAsync(Guid userId, string? status, string? cursor, int? limit, CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;
    TripStatus? statusFilter = null;
    if (status is not null && EnumWire.TryParse<TripStatus>(status, out var parsedStatus)) statusFilter = parsedStatus;
    else if (status is not null) return new CursorPageResponse<TripListItemResponse>([], null, false);
    var tripPage = await tripRepository.ListByOwnerPageAsync(userId, statusFilter, cursorPosition, CursorPagination.NormalizeLimit(limit), cancellationToken);
    return new CursorPageResponse<TripListItemResponse>(tripPage.Items.Select(trip => trip.ToListItem()).ToList(), tripPage.NextCursor, tripPage.HasMore);
  }

  public async Task<Result<TripResponse>> GetAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    return trip is null ? Errors.TripNotFound : trip.ToDto(trackingOptions.Value.BaseUrl);
  }

  public async Task<Result<TripResponse>> CreateAsync(Guid userId, TripUpsertRequest request, CancellationToken cancellationToken)
  {
    var resolvedContactIdsResult = await emergencyContactRepository.ResolveOwnedContactIdsAsync(userId, request.AlertContactIds, cancellationToken);
    if (resolvedContactIdsResult.IsFailure) return resolvedContactIdsResult.Error;
    var createTripResult = Trip.Create(userId, request.ToDetails(), request.ToSpecs(), resolvedContactIdsResult.Value);
    if (createTripResult.IsFailure) return createTripResult.Error;
    await tripRepository.AddAsync(createTripResult.Value, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return createTripResult.Value.ToDto(trackingOptions.Value.BaseUrl);
  }

  public async Task<Result<TripResponse>> UpdateAsync(Guid userId, Guid tripId, TripUpsertRequest request, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (trip.Status != TripStatus.Draft) return Errors.TripNotDraft;
    var resolvedContactIdsResult = await emergencyContactRepository.ResolveOwnedContactIdsAsync(userId, request.AlertContactIds, cancellationToken);
    if (resolvedContactIdsResult.IsFailure) return resolvedContactIdsResult.Error;
    var updateResult = trip.UpdateDetails(request.ToDetails());
    if (updateResult.IsSuccess) updateResult = trip.ReplaceWaypoints(request.ToSpecs());
    if (updateResult.IsFailure) return updateResult.Error;
    trip.SetRecipients(resolvedContactIdsResult.Value);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return trip.ToDto(trackingOptions.Value.BaseUrl);
  }

  public async Task<Result> DeleteAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (trip.Status == TripStatus.Active) return Error.Conflict("TRIP_ACTIVE", "Hãy kết thúc chuyến trước khi xoá.");
    tripRepository.Delete(trip);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }
}
