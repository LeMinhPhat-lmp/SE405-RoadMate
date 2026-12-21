using FluentValidation;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Admin.Validators;

public sealed class UpdateUserRoleRequestValidator : AbstractValidator<UpdateUserRoleRequest>
{
  public UpdateUserRoleRequestValidator()
  {
    RuleFor(x => x.Role)
      .NotEmpty()
      .Must(role => EnumWire.TryParse<UserRole>(role, out _))
      .WithErrorCode(AdminErrors.InvalidRole.Code)
      .WithMessage(AdminErrors.InvalidRole.Message);
  }
}

public sealed class BanUserRequestValidator : AbstractValidator<BanUserRequest>
{
  public BanUserRequestValidator()
  {
    RuleFor(x => x.Reason)
      .MaximumLength(AdminErrors.MaxBanReasonLength)
      .WithErrorCode(AdminErrors.BanReasonTooLong.Code)
      .WithMessage(AdminErrors.BanReasonTooLong.Message);
  }
}

public sealed class AdminModerationReasonRequestValidator : AbstractValidator<AdminModerationReasonRequest>
{
  public AdminModerationReasonRequestValidator()
  {
    RuleFor(x => x.Reason)
      .MaximumLength(AdminErrors.MaxBanReasonLength)
      .WithErrorCode(AdminErrors.BanReasonTooLong.Code)
      .WithMessage(AdminErrors.BanReasonTooLong.Message);
  }
}

public sealed class AdminResolveAlertRequestValidator : AbstractValidator<AdminResolveAlertRequest>
{
  public AdminResolveAlertRequestValidator()
  {
    RuleFor(x => x.Status)
      .NotEmpty()
      .Must(status => EnumWire.TryParse<AlertStatus>(status, out var parsed) && parsed is AlertStatus.Resolved or AlertStatus.Cancelled)
      .WithErrorCode(Errors.InvalidStatus.Code)
      .WithMessage(Errors.InvalidStatus.Message);

    RuleFor(x => x.Note)
      .MaximumLength(AdminErrors.MaxBanReasonLength)
      .WithErrorCode(AdminErrors.BanReasonTooLong.Code)
      .WithMessage(AdminErrors.BanReasonTooLong.Message);
  }
}
