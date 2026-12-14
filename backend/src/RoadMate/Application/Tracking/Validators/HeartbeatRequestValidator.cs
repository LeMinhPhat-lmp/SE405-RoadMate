using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Tracking.Validators;

public sealed class HeartbeatRequestValidator : AbstractValidator<HeartbeatRequest>
{
  public HeartbeatRequestValidator()
  {
    RuleFor(request => request)
      .Must(request => GeoPoint.Create(request.Lat, request.Lng).IsSuccess)
      .OverridePropertyName("Location")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Battery)
      .Must(battery => !battery.HasValue || BatteryLevel.Create(battery.Value).IsSuccess)
      .WithError(Errors.InvalidBattery);

    RuleFor(request => request.Speed)
      .Must(speed => !speed.HasValue || (double.IsFinite(speed.Value) && speed.Value is >= 0 and <= 500))
      .WithErrorCode("INVALID_SPEED")
      .WithMessage("Tốc độ không hợp lệ (0–500 km/h).");
  }
}
