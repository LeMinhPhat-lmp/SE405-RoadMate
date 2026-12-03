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
  }
}
