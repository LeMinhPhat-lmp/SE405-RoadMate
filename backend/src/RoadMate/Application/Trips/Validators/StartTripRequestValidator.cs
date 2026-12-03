using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Trips.Validators;

public sealed class StartTripRequestValidator : AbstractValidator<StartTripRequest>
{
  public StartTripRequestValidator(TimeProvider timeProvider)
  {
    RuleFor(request => request.ExpectedReturnTime)
      .Must(expectedReturnTime => expectedReturnTime!.Value.ToUtcOffset() > timeProvider.GetUtcNow())
      .When(request => request.ExpectedReturnTime.HasValue)
      .WithError(Errors.InvalidReturnTime);
  }
}
