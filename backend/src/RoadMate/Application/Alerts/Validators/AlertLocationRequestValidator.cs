using FluentValidation;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Application.Common;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Alerts.Validators;

public sealed class AlertLocationRequestValidator : AbstractValidator<AlertLocationRequest>
{
  public AlertLocationRequestValidator()
  {
    RuleFor(request => request)
      .Must(request => GeoPoint.Create(request.Lat, request.Lng).IsSuccess)
      .OverridePropertyName("Location")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Battery)
      .Must(battery => !battery.HasValue || BatteryLevel.Create(battery.Value).IsSuccess)
      .WithError(Errors.InvalidBattery);
  }
}
