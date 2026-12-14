using FluentValidation;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Alerts.Validators;

/// <summary>Order of checks (and codes/messages) matches the API contract.</summary>
public sealed class CreateAlertRequestValidator : AbstractValidator<CreateAlertRequest>
{
  public CreateAlertRequestValidator()
  {
    RuleFor(request => request.ClientId)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(Errors.InvalidClientId)
      .MaximumLength(ClientRequestId.MaxLength).WithError(Errors.InvalidClientId);

    RuleFor(request => request.Type)
      .Must(alertTypeValue => EnumWire.TryParse<AlertType>(alertTypeValue, out var alertType)
        && alertType is not (AlertType.LostSignal or AlertType.LateReturn))
      .WithErrorCode("INVALID_TYPE")
      .WithMessage("type phải thuộc: crash, idle, sos, offroute, lowBattery.");

    RuleFor(request => request)
      .Must(request => GeoPoint.Create(request.Lat, request.Lng).IsSuccess)
      .OverridePropertyName("Location")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Battery)
      .Must(battery => !battery.HasValue || BatteryLevel.Create(battery.Value).IsSuccess)
      .WithError(Errors.InvalidBattery);
  }
}
