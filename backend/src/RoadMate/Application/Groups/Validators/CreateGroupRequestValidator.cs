using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Groups.Validators;

public sealed class CreateGroupRequestValidator : AbstractValidator<CreateGroupRequest>
{
  public const int MaxNameLength = 100;

  public CreateGroupRequestValidator(TimeProvider timeProvider)
  {
    RuleFor(request => request.Name)
      .Cascade(CascadeMode.Stop)
      .NotEmpty()
        .WithErrorCode("INVALID_NAME")
        .WithMessage($"Tên nhóm bắt buộc, tối đa {MaxNameLength} ký tự.")
      .Must(groupName => groupName.Trim().Length <= MaxNameLength)
        .WithErrorCode("INVALID_NAME")
        .WithMessage($"Tên nhóm bắt buộc, tối đa {MaxNameLength} ký tự.");

    RuleFor(request => request)
      .Must(request => request.MeetingLat.HasValue == request.MeetingLng.HasValue &&
        (!request.MeetingLat.HasValue || GeoPoint.Create(request.MeetingLat.Value, request.MeetingLng!.Value).IsSuccess))
      .OverridePropertyName("MeetingLocation")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.DepartAt)
      .Must(departAt => departAt!.Value.ToUtcOffset() > timeProvider.GetUtcNow())
      .When(request => request.DepartAt.HasValue)
      .WithError(GroupErrors.InvalidDepartTime);
  }
}
