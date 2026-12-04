using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Groups.Validators;

public sealed class UpdateGroupSettingsRequestValidator : AbstractValidator<UpdateGroupSettingsRequest>
{
  public UpdateGroupSettingsRequestValidator()
  {
    RuleFor(request => request.Visibility)
      .Must(visibility => EnumWire.TryParse<GroupVisibility>(visibility, out _))
      .When(request => request.Visibility is not null)
      .WithError(GroupErrors.InvalidVisibility);

    RuleFor(request => request.Pace)
      .Must(ridePace => EnumWire.TryParse<RidePace>(ridePace, out _))
      .When(request => request.Pace is not null)
      .WithError(GroupErrors.InvalidRidePace);

    RuleFor(request => request.MaxMembers)
      .InclusiveBetween(Group.MinAllowedMembers, Group.MaxAllowedMembers)
      .When(request => request.MaxMembers.HasValue)
      .WithError(GroupErrors.InvalidMaxMembers);

    RuleFor(request => request.MinBikeCc)
      .InclusiveBetween(1, 3000)
      .When(request => request.MinBikeCc.HasValue)
      .WithError(GroupErrors.InvalidMinBikeCc);

    RuleFor(request => request.Description)
      .Must(description => description!.Trim().Length <= Group.MaxDescriptionLength)
      .When(request => request.Description is not null)
      .WithError(GroupErrors.DescriptionTooLong);

    RuleFor(request => request.CoverMediaPath)
      .Must(coverMediaPath => coverMediaPath!.Trim().Length <= Group.MaxCoverMediaPathLength)
      .When(request => request.CoverMediaPath is not null)
      .WithError(GroupErrors.CoverMediaPathTooLong);

    RuleFor(request => request.OriginName)
      .Must(originName => originName!.Trim().Length <= Group.MaxPlaceNameLength)
      .When(request => request.OriginName is not null)
      .WithError(GroupErrors.PlaceNameTooLong);

    RuleFor(request => request.DestName)
      .Must(destName => destName!.Trim().Length <= Group.MaxPlaceNameLength)
      .When(request => request.DestName is not null)
      .WithError(GroupErrors.PlaceNameTooLong);

    RuleFor(request => request)
      .Must(request => request.OriginLat.HasValue == request.OriginLng.HasValue &&
        (!request.OriginLat.HasValue || GeoPoint.Create(request.OriginLat.Value, request.OriginLng!.Value).IsSuccess))
      .OverridePropertyName("OriginLocation")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request)
      .Must(request => request.DestLat.HasValue == request.DestLng.HasValue &&
        (!request.DestLat.HasValue || GeoPoint.Create(request.DestLat.Value, request.DestLng!.Value).IsSuccess))
      .OverridePropertyName("DestLocation")
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Tags)
      .Must(tags => GroupTags.Normalize(tags).IsSuccess)
      .When(request => request.Tags is not null)
      .WithError(GroupErrors.TagsTooLong);
  }
}
