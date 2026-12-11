using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Application.Alerts.DTOs.Responses;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Alerts.Mappers;
using RoadMate.Application.Common;
using RoadMate.Application.Shared;
using RoadMate.Application.Trips;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Alerts.Implements;

public class AlertService(ITripRepository tripRepository, IAlertRaiser alertRaiser, IAlertReadModel alertReadModel, TimeProvider timeProvider) : IAlertService
{
  public async Task<Result<AlertResponse>> CreateAsync(Guid userId, Guid tripId, CreateAlertRequest request, CancellationToken cancellationToken)
  {
    // Request shape (clientId/type/coordinates) was validated by the request validator.
    var activeTripResult = await tripRepository.GetOwnedActiveAsync(tripId, userId, false, cancellationToken);
    if (activeTripResult.IsFailure) return activeTripResult.Error;
    EnumWire.TryParse<AlertType>(request.Type, out var alertType);
    if (alertType is AlertType.LostSignal or AlertType.LateReturn)
      return Error.Validation("INVALID_TYPE", "Loại cảnh báo này chỉ do hệ thống tự động phát hiện.");
    var raiseAlertCommand = new RaiseAlertCommand(tripId, userId, ClientRequestId.Create(request.ClientId).Value, alertType, GeoPoint.Create(request.Lat, request.Lng).Value, request.Battery, null);
    var raisedAlertResult = await alertRaiser.RaiseAsync(raiseAlertCommand, timeProvider.GetUtcNow(), cancellationToken);
    if (raisedAlertResult.IsFailure) return raisedAlertResult.Error;
    return raisedAlertResult.Value.Created
      ? raisedAlertResult.Value.Alert.ToDto(raisedAlertResult.Value.Plan.Deliveries, raisedAlertResult.Value.Plan.Acks)
      : await ExistingAsync(raisedAlertResult.Value.Alert, cancellationToken);
  }

  public async Task<Result<List<AlertResponse>>> ListAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    return (await alertReadModel.ListForTripAsync(tripId, cancellationToken)).ToList();
  }

  public async Task<Result<CursorPageResponse<AlertResponse>>> ListPageAsync(Guid userId, Guid tripId, string? cursor, int? limit, CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    var alertPage = await alertReadModel.ListForTripPageAsync(tripId, cursorPosition, CursorPagination.NormalizeLimit(limit), cancellationToken);
    return new CursorPageResponse<AlertResponse>(alertPage.Items, alertPage.NextCursor, alertPage.HasMore);
  }

  private async Task<AlertResponse> ExistingAsync(Alert alert, CancellationToken cancellationToken) =>
    (await alertReadModel.ListForTripAsync(alert.TripId, cancellationToken)).FirstOrDefault(alertResponse => alertResponse.Id == alert.Id) ?? alert.ToDto([], []);
}
