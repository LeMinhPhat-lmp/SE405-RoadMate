using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Validators;

public sealed class CreateJoinRequestRequestValidator : AbstractValidator<CreateJoinRequestRequest>
{
  public CreateJoinRequestRequestValidator()
  {
    RuleFor(request => request.Message)
      .Must(message => message!.Trim().Length <= GroupJoinRequest.MaxMessageLength)
      .When(request => request.Message is not null)
      .WithError(GroupErrors.MessageTooLong);

    RuleFor(request => request.BikeSnapshot)
      .Must(bikeSnapshot => bikeSnapshot!.Trim().Length <= GroupJoinRequest.MaxBikeSnapshotLength)
      .When(request => request.BikeSnapshot is not null)
      .WithError(GroupErrors.BikeSnapshotTooLong);
  }
}
