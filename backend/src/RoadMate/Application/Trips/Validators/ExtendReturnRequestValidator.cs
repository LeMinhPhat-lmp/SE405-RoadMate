using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Trips.Validators;

public sealed class ExtendReturnRequestValidator : AbstractValidator<ExtendReturnRequest>
{
  public ExtendReturnRequestValidator(TimeProvider timeProvider)
  {
    RuleFor(request => request.ExpectedReturnTime)
      .Must(expectedReturnTime => expectedReturnTime.ToUtcOffset() > timeProvider.GetUtcNow())
      .WithError(Errors.InvalidReturnTime);
  }
}
