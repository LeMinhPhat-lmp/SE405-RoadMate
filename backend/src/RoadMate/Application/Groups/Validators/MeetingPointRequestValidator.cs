using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Groups.Validators;

public sealed class MeetingPointRequestValidator : AbstractValidator<MeetingPointRequest>
{
  public MeetingPointRequestValidator(TimeProvider timeProvider)
  {
    RuleFor(request => request)
      .Must(request => GeoPoint.Create(request.Lat, request.Lng).IsSuccess)
      .OverridePropertyName("Location")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.DepartAt)
      .Must(departAt => departAt!.Value.ToUtcOffset() > timeProvider.GetUtcNow())
      .When(request => request.DepartAt.HasValue)
      .WithError(GroupErrors.InvalidDepartTime);
  }
}
