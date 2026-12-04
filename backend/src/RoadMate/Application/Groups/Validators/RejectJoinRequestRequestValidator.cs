using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Validators;

public sealed class RejectJoinRequestRequestValidator : AbstractValidator<RejectJoinRequestRequest>
{
  public RejectJoinRequestRequestValidator()
  {
    RuleFor(request => request.Reason)
      .Must(reason => reason!.Trim().Length <= GroupJoinRequest.MaxRejectionReasonLength)
      .When(request => request.Reason is not null)
      .WithError(GroupErrors.RejectionReasonTooLong);
  }
}
