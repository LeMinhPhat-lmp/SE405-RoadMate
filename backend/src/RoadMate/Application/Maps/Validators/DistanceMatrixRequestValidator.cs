using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Maps.DTOs.Requests;
using RoadMate.Application.Maps.Implements;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Maps.Validators;

public sealed class DistanceMatrixRequestValidator : AbstractValidator<DistanceMatrixRequest>
{
  public DistanceMatrixRequestValidator()
  {
    RuleFor(request => request)
      .Must(request => request.Origins is { Count: > 0 } && request.Destinations is { Count: > 0 })
      .OverridePropertyName("Points")
      .WithErrorCode("MISSING_POINTS")
      .WithMessage("Cần ít nhất 1 điểm xuất phát và 1 điểm đến.");

    When(request => request.Origins is { Count: > 0 } && request.Destinations is { Count: > 0 }, () =>
    {
      RuleFor(request => request)
        .Must(request => request.Origins.Count <= RoutingService.MaxMatrixOrigins && request.Destinations.Count <= RoutingService.MaxMatrixDestinations)
        .OverridePropertyName("Points")
        .WithErrorCode("TOO_MANY_POINTS")
        .WithMessage($"Tối đa {RoutingService.MaxMatrixOrigins} điểm xuất phát và {RoutingService.MaxMatrixDestinations} điểm đến.");

      RuleForEach(request => request.Origins)
        .Must(origin => origin is not null && GeoPoint.Create(origin.Lat, origin.Lng).IsSuccess)
        .WithError(Errors.InvalidLocation);

      RuleForEach(request => request.Destinations)
        .Must(destination => destination is not null && GeoPoint.Create(destination.Lat, destination.Lng).IsSuccess)
        .WithError(Errors.InvalidLocation);
    });

    RuleFor(request => request.Vehicle)
      .Must(VehicleMap.IsValid)
      .WithErrorCode("INVALID_VEHICLE")
      .WithMessage("vehicle phải là motorbike hoặc car.");
  }
}
