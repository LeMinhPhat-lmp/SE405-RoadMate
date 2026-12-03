using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Maps.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Maps.Validators;

public sealed class RefreshRouteRequestValidator : AbstractValidator<RefreshRouteRequest>
{
  public RefreshRouteRequestValidator()
  {
    RuleFor(request => request.From)
      .Must(originPoint => GeoPoint.Create(originPoint!.Lat, originPoint.Lng).IsSuccess)
      .When(request => request.From is not null)
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Vehicle)
      .Must(VehicleMap.IsValid)
      .WithErrorCode("INVALID_VEHICLE")
      .WithMessage("vehicle phải là motorbike hoặc car.");
  }
}
