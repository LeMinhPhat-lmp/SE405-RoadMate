using FluentValidation;
using RoadMate.Application.Accounts.DTOs.Requests;

namespace RoadMate.Application.Accounts.Validators;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
  public UpdateProfileRequestValidator()
  {
    RuleFor(request => request.CrashSensitivity).ValidCrashSensitivity();
    RuleFor(request => request.IdleMinutes).ValidIdleMinutes();
  }
}
