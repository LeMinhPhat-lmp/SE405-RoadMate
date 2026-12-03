using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Application.Alerts.DTOs.Responses;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Alerts.Mappers;
using RoadMate.Application.Trips;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Alerts.Implements;

/// <summary>Demo helper. dryRun (default) sends nothing; dryRun=false sends really only to Debug:AllowedPhones.</summary>
public class AlertSimulationService(ITripRepository tripRepository, IAlertRaiser alertRaiser, IOptions<DebugOptions> debugOptions, TimeProvider timeProvider) : IAlertSimulationService
{
  public static readonly Error Disabled = Error.NotFound("SIMULATOR_DISABLED", "Trình giả lập đang tắt.");

  public async Task<Result<AlertResponse>> SimulateAsync(Guid userId, SimulateAlertRequest request, CancellationToken cancellationToken)
  {
    if (!debugOptions.Value.EnableSimulator) return Disabled;
    var alertType = AlertType.Crash;
    if (request.Type is not null && !EnumWire.TryParse(request.Type, out alertType))
      return Error.Validation("INVALID_TYPE", $"type phải thuộc: {EnumWire.JoinWire<AlertType>()}.");
    var locationResult = GeoPoint.Create(request.Lat ?? 10.7769, request.Lng ?? 106.7009);   // default: Ho Chi Minh City square
    if (locationResult.IsFailure) return locationResult.Error;
    var activeTripResult = await tripRepository.GetOwnedActiveAsync(request.TripId, userId, false, cancellationToken);
    if (activeTripResult.IsFailure) return activeTripResult.Error;

    var simulationMode = request.DryRun ?? true ? SimulationMode.DryRun : SimulationMode.Live;
    var raiseAlertCommand = new RaiseAlertCommand(request.TripId, userId, ClientRequestId.Create($"sim-{Guid.NewGuid():N}").Value, alertType, locationResult.Value, 80, simulationMode);
    var raisedAlertResult = await alertRaiser.RaiseAsync(raiseAlertCommand, timeProvider.GetUtcNow(), cancellationToken);
    return raisedAlertResult.IsFailure ? raisedAlertResult.Error : raisedAlertResult.Value.Alert.ToDto(raisedAlertResult.Value.Plan.Deliveries, raisedAlertResult.Value.Plan.Acks);
  }
}
