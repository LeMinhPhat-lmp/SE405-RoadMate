using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Maps.DTOs.Requests;
using RoadMate.Application.Maps.Implements;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Maps.Validators;

public sealed class DirectionsRequestValidator : AbstractValidator<DirectionsRequest>
{
  public DirectionsRequestValidator()
  {
    RuleFor(request => request)
      .Must(request => request.Origin is not null && request.Destination is not null)
      .OverridePropertyName("Points")
      .WithErrorCode("MISSING_POINTS")
      .WithMessage("Thiếu điểm đi hoặc điểm đến.");

    When(request => request.Origin is not null && request.Destination is not null, () =>
    {
      RuleFor(request => request.Waypoints)
        .Must(waypoints => waypoints is null || waypoints.Count <= RoutingService.MaxWaypoints)
        .WithErrorCode("TOO_MANY_WAYPOINTS")
        .WithMessage($"Tối đa {RoutingService.MaxWaypoints} điểm dừng.");

      RuleFor(request => request.Origin)
        .Must(origin => GeoPoint.Create(origin.Lat, origin.Lng).IsSuccess)
        .WithError(Errors.InvalidLocation);

      RuleForEach(request => request.Waypoints)
        .Must(waypoint => waypoint is not null && GeoPoint.Create(waypoint.Lat, waypoint.Lng).IsSuccess)
        .WithError(Errors.InvalidLocation)
        .When(request => request.Waypoints is not null);

      RuleFor(request => request.Destination)
        .Must(destination => GeoPoint.Create(destination.Lat, destination.Lng).IsSuccess)
        .WithError(Errors.InvalidLocation);
    });

    RuleFor(request => request.Vehicle)
      .Must(VehicleMap.IsValid)
      .WithErrorCode("INVALID_VEHICLE")
      .WithMessage("vehicle phải là motorbike hoặc car.");
  }
}
